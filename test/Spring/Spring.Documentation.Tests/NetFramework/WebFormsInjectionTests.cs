using System.Web;
using NUnit.Framework;

namespace Shop.WebFormsInjection
{
    using Shop.WebForms;

    #region web-forms-injection-control
    public partial class OrderCount : System.Web.UI.UserControl
    {
        public IOrderRepository Repository { get; set; }

        protected void Page_Load(object sender, EventArgs e)
            => CountLabel.Text = $"{Repository.OpenOrders().Count} open orders";
    }
    #endregion

    public partial class OrderCount
    {
        protected global::System.Web.UI.WebControls.Label CountLabel;
    }

    public class ShopMaster : System.Web.UI.MasterPage
    {
        public string Title { get; set; }
    }

    #region web-forms-injection-handler
    public class OrderHandler : IHttpHandler
    {
        public IOrderRepository Repository { get; set; }

        public bool IsReusable => true;

        public void ProcessRequest(HttpContext context)
            => context.Response.Write(string.Join(",", Repository.OpenOrders()));
    }
    #endregion

    public class OrderHeaderModule : IHttpModule
    {
        public IOrderRepository Repository { get; set; }

        // Has its values here, because Web.config lists it after the module of Spring.
        public void Init(HttpApplication application)
        {
            var orders = Repository.OpenOrders();
            application.PreSendRequestHeaders += (_, _) => application.Response.AddHeader("X-Orders", orders.Count.ToString());
        }

        public void Dispose()
        {
        }
    }
}

namespace Shop.Tests
{
    public class WebFormsInjectionTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [Test]
        public void ControlAndMasterPageAreFilledOnAPageWithoutDefinition()
        {
            var answer = _shop.Get("Home.aspx");

            Assert.That(answer.Text, Is.EqualTo("My shop 2 open orders"), answer.Body);
            Assert.That(answer.Body, Does.Contain("maxlength=\"50\""));
            Assert.That(answer.Body, Does.Not.Contain("maxlength=\"5\""), "the definition wins over the markup");
        }

        [Test]
        public void ControlThatIsLoadedByCodeIsFilledToo()
        {
            Assert.That(_shop.Get("Dynamic.aspx").Text, Is.EqualTo("2 open orders"));
        }

        [Test]
        public void ObjectWithTheNameOfThePageIsTakenForItsDefinition()
        {
            Assert.That(_shop.Get("Customers.aspx").Text, Does.Contain("Object named 'Customers' must be of type [System.Web.IHttpHandler]"));
        }

        [Test]
        public void PanelSwitchesInjectionOff()
        {
            var answer = _shop.Get("NotInjected.aspx");

            Assert.That(answer.Body, Does.Contain("<input name=\"Search\""));
            Assert.That(answer.Body, Does.Not.Contain("maxlength"));
        }

        [Test]
        public void HandlerIsAnObjectOfTheContainer()
        {
            Assert.That(_shop.Get("orders.ashx").Text, Is.EqualTo("books,coffee"));
            Assert.That(_shop.Get("other.ashx").Status, Is.EqualTo(404));
        }

        [Test]
        public void ModuleIsFilled()
        {
            Assert.That(_shop.Get("Home.aspx").Headers["X-Orders"], Is.EqualTo("2"));
        }
    }
}
