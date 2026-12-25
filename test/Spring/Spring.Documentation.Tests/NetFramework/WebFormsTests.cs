using NUnit.Framework;

namespace Shop.WebForms
{
    public interface IOrderRepository
    {
        IReadOnlyList<string> OpenOrders();
    }

    public class InMemoryOrderRepository : IOrderRepository
    {
        public IReadOnlyList<string> OpenOrders() => ["books", "coffee"];
    }
}

namespace Shop.WebForms
{
    #region web-forms-page
    public partial class Orders : System.Web.UI.Page
    {
        public IOrderRepository Repository { get; set; }

        protected void Page_Load(object sender, EventArgs e)
        {
            OrderList.DataSource = Repository.OpenOrders();
            OrderList.DataBind();
        }
    }
    #endregion

    public class Report : System.Web.UI.Page
    {
        public IOrderRepository Repository { get; set; }
    }

    // Visual Studio writes this part.
    public partial class Orders
    {
        protected global::System.Web.UI.WebControls.Repeater OrderList;
    }
}

namespace Shop.Tests
{
    public class WebFormsTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [Test]
        public void PageGetsItsRepository()
        {
            var answer = _shop.Get("Orders.aspx");

            Assert.That(answer.Status, Is.EqualTo(200), answer.Text);
            Assert.That(answer.Text, Is.EqualTo("books coffee"));
        }

        [Test]
        public void PageInAFolderIsDefinedWithItsPath()
        {
            Assert.That(_shop.Get("Admin/Report.aspx").Text, Does.StartWith("2 orders"));
        }

        // Spring.Util.ConfigurationUtils.GetSection keeps the first spring/context section for the whole application.
        [Test]
        public void ContainerInTheWebConfigOfAFolderIsIgnored()
        {
            Assert.That(_shop.Get("Admin/Report.aspx").Text, Does.EndWith("False"));
        }
    }
}
