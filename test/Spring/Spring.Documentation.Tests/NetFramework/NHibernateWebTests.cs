using NUnit.Framework;

namespace Shop.NHibernateWeb
{
    using NHibernate;
    using Spring.Data.NHibernate;
    using Spring.Transaction.Support;
    using Spring.Web.Conversation;

    [Serializable]
    public class Customer
    {
        public virtual int Id { get; set; }
        public virtual string Name { get; set; }
        public virtual IList<Order> Orders { get; set; } = [];
    }

    [Serializable]
    public class Order
    {
        public virtual int Id { get; set; }
        public virtual string Product { get; set; }
    }

    public class SomeCustomer
    {
        public ISessionFactory SessionFactory { get; set; }

        public void Create()
        {
            using var session = SessionFactory.OpenSession();
            session.Save(new Customer { Id = 1, Name = "Ada", Orders = { new Order { Id = 1, Product = "books" }, new Order { Id = 2, Product = "coffee" } } });
            session.Flush();
        }
    }

    public class CustomerPage : System.Web.UI.Page
    {
        public ISessionFactory SessionFactory { get; set; }

        public HibernateTransactionManager TransactionManager { get; set; }

        public Customer Customer { get; set; }

        protected override void OnLoad(EventArgs e)
        {
            Customer = SessionFactory.GetCurrentSession().Get<Customer>(1);

            if (Request.QueryString["name"] is { } name)
            {
                Customer.Name = name;
            }

            if (Request.QueryString["transaction"] is { } inTransaction)
            {
                new TransactionTemplate(TransactionManager).Execute(_ => Customer.Name = inTransaction);
            }
        }
    }

    #region nhibernate-web-conversation-page
    public class EditCustomer : System.Web.UI.Page
    {
        public IConversationState Conversation { get; set; }

        public Customer Customer { get; private set; }

        protected override void OnInit(EventArgs e)
        {
            Conversation.StartResumeConversation();

            var session = Conversation.SessionFactory.GetCurrentSession();
            Customer = session.Get<Customer>(1); // read once, then the same object in each request

            if (Request.QueryString["name"] is { } name)
            {
                Customer.Name = name;
            }

            if (Request.QueryString["save"] != null)
            {
                try
                {
                    using var transaction = session.BeginTransaction();
                    session.Flush();
                    transaction.Commit();
                }
                finally
                {
                    Conversation.EndConversation();
                }
            }
        }
    }
    #endregion
}

namespace Shop.Tests
{
    public class NHibernateWebTests
    {
        private WebHost _shop;

        [OneTimeSetUp]
        public void Start()
        {
            // ASP.NET runs copies of the assemblies, which don't have the native library of SQLite beside them.
            Environment.SetEnvironmentVariable("PreLoadSQLite_BaseDirectory", AppDomain.CurrentDomain.BaseDirectory);
            _shop = WebHost.Of("NHibernateWeb");
        }

        [Test]
        public void PageLoadsWhileItIsRendered()
        {
            Assert.That(_shop.Get("CustomerPage.aspx").Text, Does.EndWith(": 2 orders"));
        }

        [Test]
        public void OnlyChangesInATransactionAreSaved()
        {
            _shop.Get("CustomerPage.aspx?transaction=Grace");
            Assert.That(_shop.Get("CustomerPage.aspx").Text, Does.StartWith("Grace"));

            Assert.That(_shop.Get("CustomerPage.aspx?name=Linus").Text, Does.StartWith("Linus"));
            Assert.That(_shop.Get("CustomerPage.aspx").Text, Does.StartWith("Grace"));
        }

        [Test]
        public void ConversationKeepsTheSessionUntilItEnds()
        {
            _shop.NewVisitor().Get("EditCustomer.aspx?name=Barbara");
            Assert.That(_shop.Get("EditCustomer.aspx").Text, Is.EqualTo("Barbara: 2 orders"));
            Assert.That(_shop.Get("CustomerPage.aspx").Text, Does.Not.StartWith("Barbara"), "saved too early");

            _shop.Get("EditCustomer.aspx?save=1");
            Assert.That(_shop.Get("CustomerPage.aspx").Text, Does.StartWith("Barbara"));
            Assert.That(_shop.Get("EditCustomer.aspx").Text, Does.StartWith("Barbara"), "a new conversation");
        }

        [Test]
        public void ConversationAndModuleCannotShareASessionFactory()
        {
            Assert.That(_shop.NewVisitor().Get("SameFactory.aspx").Text, Does.Contain("Participating in existing NHibernate SessionFactory IS NOT ALLOWED"));
        }
    }
}
