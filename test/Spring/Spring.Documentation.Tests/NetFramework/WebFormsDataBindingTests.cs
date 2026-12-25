using NUnit.Framework;
using Spring.DataBinding;
using Spring.Globalization.Formatters;

namespace Shop.WebFormsDataBinding
{
    [Serializable]
    public class Customer
    {
        public string Name { get; set; }
        public decimal CreditLimit { get; set; }
    }

    public class CustomerRepository
    {
        private Customer _saved = new() { Name = "Ada", CreditLimit = 1500 };

        public Customer Find() => new() { Name = _saved.Name, CreditLimit = _saved.CreditLimit };

        public void Save(Customer customer) => _saved = customer;
    }

    #region web-forms-data-binding-page
    public partial class EditCustomer : Spring.Web.UI.Page
    {
        public CustomerRepository Customers { get; set; }

        public Customer Customer { get; set; }

        protected override void InitializeModel() => Customer = Customers.Find();
        protected override object SaveModel() => Customer;
        protected override void LoadModel(object savedModel) => Customer = (Customer) savedModel ?? Customers.Find();

        protected override void InitializeDataBindings()
        {
            BindingManager.AddBinding("NameBox.Text", "Customer.Name");
            BindingManager.AddBinding("LimitBox.Text", "Customer.CreditLimit")
                .SetErrorMessage("limit.invalid", "LimitErrors");
        }

        protected void Save(object sender, EventArgs e)
        {
            if (ValidationErrors.IsEmpty)
            {
                Customers.Save(Customer);
            }
        }
    }
    #endregion

    public partial class EditCustomer
    {
        protected global::System.Web.UI.WebControls.TextBox NameBox;
        protected global::System.Web.UI.WebControls.TextBox LimitBox;
    }

    public class WithFormatter : Spring.Web.UI.Page
    {
        protected global::System.Web.UI.WebControls.TextBox FirstVisitorBox;
        protected global::System.Web.UI.WebControls.TextBox PriceBox;
        protected global::System.Web.UI.WebControls.TextBox ReadOnlyBox;
        protected global::System.Web.UI.WebControls.CheckBox PaidBox;
        protected global::System.Web.UI.WebControls.DropDownList CountryList;
        protected global::System.Web.UI.WebControls.ListBox SizeList;

        public decimal Price { get; set; } = 1234.5m;
        public bool Paid { get; set; } = true;
        public string Country { get; set; } = "FI";
        public string Name { get; set; } = "Ada";
        public List<int> Sizes { get; } = [1, 3];

        public string Values => FormattableString.Invariant($"{Price}|{Paid}|{Country}|{Name}|{string.Join("+", Sizes)}");

        protected override void InitializeDataBindings()
        {
            BindingManager.AddBinding("FirstVisitorBox.Text", "Price", BindingDirection.TargetToSource, new CurrencyFormatter());
            #region web-forms-data-binding-formatter
            BindingManager.AddBinding("PriceBox.Text", "Price", new CurrencyFormatter("en-US"));
            #endregion
            #region web-forms-data-binding-direction
            BindingManager.AddBinding("ReadOnlyBox.Text", "Name", BindingDirection.TargetToSource);
            #endregion
            BindingManager.AddBinding("PaidBox.Checked", "Paid");
            BindingManager.AddBinding("CountryList.SelectedValue", "Country");
            #region web-forms-data-binding-list
            BindingManager.AddBinding(new MultipleSelectionListControlBinding(
                "SizeList", "Sizes", BindingDirection.Bidirectional, new IntegerFormatter()));
            #endregion
        }
    }

    public class Plain : Spring.Web.UI.Page
    {
        protected global::System.Web.UI.WebControls.TextBox PriceBox;
        protected global::System.Web.UI.WebControls.TextBox AmountBox;
        protected global::System.Web.UI.WebControls.TextBox DayBox;

        public decimal Price { get; set; } = 1234.5m;
        public int? Amount { get; set; } = 7;
        public DateTime Day { get; set; } = new(2026, 12, 25);

        public string Values => FormattableString.Invariant($"{Price}|{Amount}|{Day:yyyy-MM-dd}");

        protected override void InitializeDataBindings()
        {
            BindingManager.AddBinding("PriceBox.Text", "Price");
            BindingManager.AddBinding("AmountBox.Text", "Amount");
            BindingManager.AddBinding("DayBox.Text", "Day");
        }
    }

    public class EditCustomerPanel : EditCustomer
    {
        protected override void InitializeDataBindings()
        {
        }
    }
}

namespace Shop.Tests
{
    public class WebFormsDataBindingTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        [TestCase("EditCustomer.aspx", "2000.5")]
        [TestCase("EditCustomerPanel.aspx", "$2,000.50")]
        public void ValuesGoToTheControlsAndBack(string page, string limit)
        {
            _shop.NewVisitor("en-US").Get(page);
            _shop.Submit(page, "SaveButton", "NameBox=Grace", "LimitBox=" + limit);

            Assert.That(_shop.NewVisitor("en-US").Get(page).Body, Does.Contain("value=\"Grace\"").And.Contain($"value=\"{limit}\""));
        }

        [TestCase("EditCustomer.aspx", "The credit limit is not a number.")]
        [TestCase("EditCustomerPanel.aspx", "limit.invalid", Description = "The page has no text for it")]
        public void InputThatIsNoNumberStaysInTheControl(string page, string message)
        {
            _shop.NewVisitor("en-US").Get(page);
            var answer = _shop.Submit(page, "SaveButton", "NameBox=Linus", "LimitBox=much");

            Assert.That(answer.Body, Does.Contain("value=\"much\"").And.Contain($"<span>{message} </span>"));
            Assert.That(_shop.NewVisitor("en-US").Get(page).Body, Does.Not.Contain("Linus"), "saved");
        }

        [Test]
        public void PostWithoutASessionStartsWithTheSavedCustomer()
        {
            _shop.NewVisitor("en-US").Get("EditCustomer.aspx");
            var answer = _shop.NewVisitor("en-US").Submit("EditCustomer.aspx", "SaveButton", "NameBox=Barbara", "LimitBox=10");

            Assert.That(answer.Body, Does.Contain("value=\"Barbara\""));
        }

        [Test]
        public void WithoutFormatterTheCultureOfTheVisitorCounts()
        {
            var answer = _shop.NewVisitor("de-DE").Get("Plain.aspx");
            Assert.That(answer.Body, Does.Contain("value=\"1234,5\"").And.Contain("value=\"25.12.2026\""));

            answer = _shop.Submit("Plain.aspx", "SaveButton", "PriceBox=99,5", "AmountBox=", "DayBox=24.12.2026");
            Assert.That(answer.Text, Is.EqualTo("ok 99.5||2026-12-24"));

            answer = _shop.Submit("Plain.aspx", "SaveButton", "PriceBox=", "AmountBox=", "DayBox=24.12.2026");
            Assert.That(answer.Text, Does.StartWith("errors"), "no price");
        }

        [Test]
        public void FormatterKeepsTheCultureOfTheFirstVisitor()
        {
            _shop.NewVisitor("en-US").Get("WithFormatter.aspx");

            Assert.That(_shop.NewVisitor("de-DE").Get("WithFormatter.aspx").Body, Does.Contain("name=\"FirstVisitorBox\" type=\"text\" value=\"$1,234.50\""));
        }

        [Test]
        public void OtherControlsAndDirections()
        {
            var body = _shop.NewVisitor("en-US").Get("WithFormatter.aspx").Body;
            Assert.That(body, Does.Contain("value=\"Ada\"").And.Contain("checked=\"checked\"").And.Contain("selected=\"selected\" value=\"FI\"")
                .And.Contain("selected=\"selected\" value=\"1\"").And.Contain("selected=\"selected\" value=\"3\""));

            var answer = _shop.Submit("WithFormatter.aspx", "SaveButton", "PriceBox=$2.50", "ReadOnlyBox=Eve", "CountryList=SE", "SizeList=2");
            Assert.That(answer.Text, Does.EndWith("ok 2.5|True|SE|Ada|2"));
        }
    }
}
