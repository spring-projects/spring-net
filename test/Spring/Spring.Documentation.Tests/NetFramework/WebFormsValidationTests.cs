using NUnit.Framework;
using Spring.Validation;
using Spring.Web.UI.Validation;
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
        public void MessagesAreNotEncoded()
        {
            foreach (var renderer in new IValidationErrorsRenderer[] { new DivValidationErrorsRenderer(), new SpanValidationErrorsRenderer() })
            {
                var html = new StringWriter();
                renderer.RenderErrors(null, new HtmlTextWriter(html), ["<b>A</b>"]);
                Assert.That(html.ToString(), Does.Contain("<b>A</b>"));
            }
        }
    }
}
