using System.Globalization;
using NUnit.Framework;

namespace Shop.WebFormsLocalization
{
    #region web-forms-localization-page
    public partial class Welcome : Spring.Web.UI.Page
    {
        protected void Page_PreRender(object sender, EventArgs e)
            => Orders.Text = GetMessage("orders.open", 2);

        protected void ChooseFinnish(object sender, EventArgs e)
            => UserCulture = new CultureInfo("fi-FI");
    }
    #endregion

    public partial class Welcome
    {
        protected global::System.Web.UI.WebControls.Label Greeting;
        protected global::System.Web.UI.WebControls.Label Orders;
        protected global::System.Web.UI.WebControls.Label Cultures;

        protected override void OnLoad(EventArgs e)
        {
            if (Cultures != null)
            {
                Cultures.Text = CultureInfo.CurrentCulture.Name + "/" + CultureInfo.CurrentUICulture.Name;
            }
        }
    }
}

namespace Shop.Tests
{
    public class WebFormsLocalizationTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [Test]
        public void ChosenLanguageStays()
        {
            Assert.That(_shop.NewVisitor("en-US").Get("Welcome.aspx").Text, Is.EqualTo("Welcome 2 open orders"));

            var answer = _shop.Submit("Welcome.aspx", "Finnish");
            Assert.That(answer.Text, Is.EqualTo("Tervetuloa 2 avointa tilausta"));
            Assert.That(answer.Headers["Set-Cookie"], Does.StartWith("Spring.UserLocale=fi-FI"));

            Assert.That(_shop.Get("Welcome.aspx").Text, Is.EqualTo("Tervetuloa 2 avointa tilausta"));
        }

        [Test]
        public void LanguageOfTheBrowserIsTheDefault()
        {
            var answer = _shop.NewVisitor("fi-FI,en;q=0.5").Get("WelcomeByBrowser.aspx");
            Assert.That(answer.Text, Is.EqualTo("Tervetuloa 2 avointa tilausta fi-FI/fi-FI"));
            Assert.That(answer.Body, Does.Contain("Images/fi/flag.png"));

            Assert.That(_shop.NewVisitor("sv-SE").Get("WelcomeByBrowser.aspx").Text, Does.StartWith("Welcome 2 open orders"));
        }

        [Test]
        public void DefaultResolverCannotChangeTheLanguage()
        {
            _shop.NewVisitor("en-US").Get("WelcomeByBrowser.aspx");

            Assert.That(_shop.Submit("WelcomeByBrowser.aspx", "Finnish").Text, Does.Contain("NotSupportedException"));
        }
    }
}
