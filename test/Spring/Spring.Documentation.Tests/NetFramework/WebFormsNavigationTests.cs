using NUnit.Framework;

namespace Shop.WebFormsNavigation
{
    #region web-forms-navigation-page
    public partial class Checkout : Spring.Web.UI.Page
    {
        public string OrderId { get; set; } = "A 7";

        protected void Pay(object sender, EventArgs e) => SetResult("paid");
    }
    #endregion

    public partial class Checkout
    {
        protected global::System.Web.UI.WebControls.HyperLink ReceiptLink;

        protected void Empty(object sender, EventArgs e) => SetResult("empty");

        protected void Unknown(object sender, EventArgs e) => SetResult("lost");

        protected override void OnLoad(EventArgs e)
        {
            ReceiptLink.NavigateUrl = GetResultUrl("paid");
            #region web-forms-navigation-scripts
            RegisterStyleFile("checkout", "checkout.css");
            RegisterHeadScriptFile("checkout", "checkout.js");
            RegisterHeadScriptBlock("order", "var order = 'A7';");
            #endregion
            base.OnLoad(e);
        }
    }
}

namespace Shop.Tests
{
    public class WebFormsNavigationTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [Test]
        public void ResultRedirects()
        {
            _shop.Get("Checkout.aspx");
            var answer = _shop.Submit("Checkout.aspx", "PayButton");
            Assert.That(answer.Status, Is.EqualTo(302));
            Assert.That(answer.Location, Is.EqualTo("/shop/Receipt.aspx?order=A+7"));
        }

        [Test]
        public void ResultTransfersByDefault()
        {
            _shop.Get("CartPage.aspx?add=books");
            _shop.Get("Checkout.aspx");
            var answer = _shop.Submit("Checkout.aspx", "EmptyButton");
            Assert.That(answer.Status, Is.EqualTo(200));
            Assert.That(answer.Text, Is.EqualTo("books"));
        }

        [Test]
        public void UnknownResultFails()
        {
            _shop.Get("Checkout.aspx");
            var answer = _shop.Submit("Checkout.aspx", "UnknownButton");
            Assert.That(answer.Status, Is.EqualTo(500));
            Assert.That(answer.Text, Does.Contain("ArgumentOutOfRangeException"));
        }

        [Test]
        public void HeadHasLinksAndScripts()
        {
            var body = _shop.Get("Checkout.aspx").Body;
            Assert.That(body, Does.Contain("href=\"/shop/CSS/checkout.css\"").And.Contain("src=\"/shop/Scripts/checkout.js\"").And.Contain("var order = 'A7';"));
        }
    }
}
