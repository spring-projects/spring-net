using System.Globalization;
using System.Web;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Validation;
using Spring.Web.UI.Controls;
using HtmlTextWriter = System.Web.UI.HtmlTextWriter;

namespace Shop.WebFormsValidation
{
    public class Customer
    {
        public string Name { get; set; }
        public int? Age { get; set; }
    }

    public partial class SignUp : Spring.Web.UI.Page
    {
        public Customer Customer { get; } = new();

        protected override void InitializeDataBindings()
        {
            BindingManager.AddBinding("NameBox.Text", "Customer.Name");
            BindingManager.AddBinding("AgeBox.Text", "Customer.Age");
        }

        #region web-forms-validation-page
        public IValidator SignUpValidator { get; set; }

        protected void Save(object sender, EventArgs e)
        {
            if (Validate(Customer, SignUpValidator) && ValidationErrors.IsEmpty)
            {
                Response.Write("saved");
            }
        }
        #endregion
    }

    public partial class SignUp
    {
        protected global::System.Web.UI.WebControls.TextBox NameBox;
        protected global::System.Web.UI.WebControls.TextBox AgeBox;
    }
}

namespace Shop.Tests
{
    public class WebFormsValidationTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [Test]
        public void MessagesAppearWhereTheProviderSays()
        {
            _shop.Get("SignUp.aspx");
            var answer = _shop.Submit("SignUp.aspx", "SaveButton", "NameBox=", "AgeBox=20");
            Assert.That(answer.Text, Is.EqualTo("Please enter your name. Please enter your name."));
        }

        [Test]
        public void ValidInputIsSaved()
        {
            _shop.Get("SignUp.aspx");
            Assert.That(_shop.Submit("SignUp.aspx", "SaveButton", "NameBox=Ada", "AgeBox=20").Text, Is.EqualTo("saved"));
        }

        [Test]
        public void ValidatorDoesNotSeeInputThatIsNoNumber()
        {
            _shop.Get("SignUp.aspx");
            var answer = _shop.Submit("SignUp.aspx", "SaveButton", "NameBox=Ada", "AgeBox=many");
            Assert.That(answer.Text, Is.Empty, "neither saved nor a message, because the binding has none");
        }

        [Test]
        public void MessageContainsTheParameter()
        {
            _shop.Get("SignUp.aspx");
            Assert.That(_shop.Submit("SignUp.aspx", "SaveButton", "NameBox=Ada", "AgeBox=2").Text, Is.EqualTo("2 is too young."));
        }

        [Test]
        public void ParametersAreEncodedAndTheTextIsNot()
        {
            Assert.That(Render(new ValidationSummary(), "A & <i>B</i>"), Does.Contain("<b>A &amp; &lt;i&gt;B&lt;/i&gt;</b> is taken."));
            Assert.That(Render(new ValidationError(), "A & <i>B</i>"), Does.Contain("<b>A &amp; &lt;i&gt;B&lt;/i&gt;</b> is taken."));
            Assert.That(Render(new ValidationError(), new HtmlString("A &amp; <i>B</i>")), Does.Contain("<b>A &amp; <i>B</i></b> is taken."));
        }

        private static string Render(AbstractValidationControl control, object name)
        {
            var messages = new StaticMessageSource();
            messages.AddMessage("name.taken", CultureInfo.CurrentUICulture, "<b>{0}</b> is taken.");
            control.MessageSource = messages;
            control.ValidationErrors = new ValidationErrors();
            control.ValidationErrors.AddError(control.Provider, new ErrorMessage("name.taken", name));

            var html = new StringWriter();
            control.RenderControl(new HtmlTextWriter(html));
            return html.ToString();
        }
    }
}
