using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Validation;
using Spring.Validation.Actions;
using Spring.Validation.Validators;

namespace Shop.Validation
{
    public class Order
    {
        public string Customer { get; set; }

        public string Email { get; set; }

        public DateTime Placed { get; set; }

        public DateTime? Ships { get; set; }

        public List<Line> Lines { get; set; } = [];
    }

    public class Line
    {
        public string Product { get; set; }

        public int Count { get; set; }
    }

    #region validation-service
    public class OrderService(IValidator orderValidator)
    {
        public void Place(Order order)
        {
            var errors = new ValidationErrors();
            if (!orderValidator.Validate(order, errors))
            {
                throw new ValidationException("The order has errors.", errors);
            }

            // ... save the order ...
        }
    }
    #endregion

    #region validation-code
    [Configuration]
    public class OrderConfiguration
    {
        [ObjectDef]
        public virtual IValidator OrderValidator() => new ValidatorGroup
        {
            Validators =
            {
                new RequiredValidator("Customer", when: null)
                {
                    Actions = { new ErrorMessageAction("customer.required", "order") }
                },
                new ConditionValidator("Ships >= Placed", when: "Ships != null")
                {
                    Actions = { new ErrorMessageAction("ships.tooEarly", "order") }
                }
            }
        };

        [ObjectDef]
        public virtual OrderService OrderService() => new OrderService(OrderValidator());
    }
    #endregion

    #region validation-own
    public class EvenNumberValidator : BaseSimpleValidator
    {
        protected override bool Validate(object value) => (int) value % 2 == 0;
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.Validation;

    public class ValidationTests
    {
        private static readonly DateTime s_today = new(2026, 12, 25);

        private static Order Good() => new()
        {
            Customer = "Ada",
            Email = "ada@shop.example",
            Placed = s_today,
            Lines = [new Line { Product = "book", Count = 2 }]
        };

        private static Order Bad() => new()
        {
            Placed = s_today,
            Ships = s_today.AddDays(-1)
        };

        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(OrderConfiguration));
            context.Refresh();

            Check(context.GetObject<OrderService>());
        }

        [Test]
        public void Xml()
        {
            using var context = Start();

            Check(context.GetObject<OrderService>());
        }

        private static void Check(OrderService service)
        {
            Assert.That(() => service.Place(Good()), Throws.Nothing);

            var exception = Assert.Throws<ValidationException>(() => service.Place(Bad()));
            Assert.That(exception.ValidationErrors.GetErrors("order").Select(x => x.Id), Is.EqualTo(new[] { "customer.required", "ships.tooEarly" }));
        }

        [Test]
        public void Collections()
        {
            using var context = Start();
            var order = Good();
            order.Lines.Add(new Line { Product = "coffee", Count = 0 });
            order.Lines.Add(new Line { Product = "tea", Count = 0 });

            Assert.That(Errors(context, "linesValidator", order), Is.EqualTo(new[] { "line.count(coffee)", "line.count(tea)" }));
            Assert.That(Errors(context, "linesValidator", Good()), Is.Empty);
            // Without validate-all, the first wrong element ends it.
            Assert.That(Errors(context, "defaultLinesValidator", order), Has.Length.EqualTo(1));
            Assert.That(Errors(context, "nestedValidator", order), Has.Length.EqualTo(2));
        }

        [Test]
        public void Groups()
        {
            using var context = Start();

            Assert.That(Errors(context, "contactValidator", new Order { Customer = "Ada" }), Is.Empty);
            Assert.That(Errors(context, "contactValidator", new Order()), Is.EqualTo(new[] { "customer.required", "email.required" }));
            // Exactly one of the two.
            Assert.That(Errors(context, "exclusiveValidator", new Order { Customer = "Ada" }), Is.Empty);
            Assert.That(Errors(context, "exclusiveValidator", new Order { Customer = "Ada", Email = "ada@shop.example" }), Is.EqualTo(new[] { "contact.both" }));
            // The first failure ends the group.
            Assert.That(Errors(context, "fastValidator", new Order()), Is.EqualTo(new[] { "customer.required" }));
        }

        [Test]
        public void Messages()
        {
            using var context = Start();
            var errors = new ValidationErrors();
            context.GetObject<IValidator>("linesValidator").Validate(new Order { Lines = [new Line { Product = "tea" }] }, errors);

            var messages = (StaticMessageSource) context.MessageSource;
            messages.AddMessage("line.count", System.Globalization.CultureInfo.CurrentUICulture, "How many of {0}?");

            #region validation-messages
            IList<string> texts = errors.GetResolvedErrors("lines", context.MessageSource);
            #endregion
            Assert.That(texts, Is.EqualTo(new[] { "How many of tea?" }));

            ErrorMessage error = errors.GetErrors("lines").Single();
            Assert.That(error.Id, Is.EqualTo("line.count"));
            Assert.That(error.Parameters, Is.EqualTo(new[] { "tea" }));

            errors.AddError("lines", new ErrorMessage("nothing", null));
            Assert.That(() => errors.GetResolvedErrors("lines", context.MessageSource), Throws.TypeOf<NoSuchMessageException>());
        }

        [Test]
        public void Exception()
        {
            using var context = Start();
            var validator = context.GetObject<IValidator>("strictValidator");

            Assert.That(() => validator.Validate(Good(), new ValidationErrors()), Throws.Nothing);
            var exception = Assert.Throws<ValidationException>(() => validator.Validate(Bad(), new ValidationErrors()));
            Assert.That(exception.ValidationErrors.GetErrors("order").Single().Id, Is.EqualTo("customer.required"));
        }

        [Test]
        public void Parameters()
        {
            using var context = Start();
            var validator = context.GetObject<IValidator>("limitValidator");

            var order = Good();
            var errors = new ValidationErrors();

            #region validation-parameters
            var parameters = new Dictionary<string, object> { ["maxLines"] = 3 };
            bool valid = validator.Validate(order, parameters, errors);
            #endregion

            Assert.That(valid);
            parameters["maxLines"] = 0;
            Assert.That(validator.Validate(order, parameters, errors), Is.False);
        }

        [Test]
        public void OwnValidator()
        {
            using var context = Start();

            Assert.That(Errors(context, "pairsValidator", new Line { Count = 2 }), Is.Empty);
            Assert.That(Errors(context, "pairsValidator", new Line { Count = 3 }), Is.EqualTo(new[] { "line.pairs" }));
        }

        [TestCase("", false)]
        [TestCase(" ", false)]
        [TestCase(0, false)]
        [TestCase(null, false)]
        [TestCase(false, true)]
        public void Required(object value, bool valid) => Assert.That(Test(new RequiredValidator("#this", null), value), Is.EqualTo(valid));

        [Test]
        public void RequiredCollections() => Assert.That(Test(new RequiredValidator("#this", null), new List<Line>()));

        [TestCase("AB-12", true)]
        [TestCase("AB-123", false)]
        [TestCase("", true)]
        public void Regex(string value, bool valid) =>
            Assert.That(Test(new RegularExpressionValidator("#this", null, "[A-Z]{2}-[0-9]{2}"), value), Is.EqualTo(valid));

        [Test]
        public void RegexInXml()
        {
            using var context = Start();

            Assert.That(Errors(context, "codeValidator", new Line { Product = "AB-12" }), Is.Empty);
            Assert.That(Errors(context, "codeValidator", new Line { Product = "tea" }), Is.EqualTo(new[] { "line.code" }));
        }

        [Test]
        public void RegexNeedsAString() => Assert.That(
            () => new RegularExpressionValidator("Email", null, "a").Validate(new Order(), new ValidationErrors()), Throws.ArgumentException);

        [TestCase("ada@shop.fi", true)]
        [TestCase("ada@shop.info", true)]
        [TestCase("ada@shop.example", false)]
        [TestCase("ada+books@shop.fi", false)]
        public void EmailIsStrict(string value, bool valid) => Assert.That(Test(new EmailValidator("#this", null), value), Is.EqualTo(valid));

        [TestCase("https://shop.fi/a?x=1", true)]
        [TestCase("https://shop.fi:8080/a", false)]
        [TestCase("https://Shop.fi", false)]
        [TestCase("https://shop.fi?x=1", false)]
        public void UrlIsStrict(string value, bool valid) => Assert.That(Test(new UrlValidator("#this", null), value), Is.EqualTo(valid));

        [Test]
        public void CreditCardNeedsAType()
        {
            const string card = "4111111111111111";

            Assert.That(Test(new CreditCardValidator("#this", null, new Visa()), card));
            Assert.That(() => Test(new CreditCardValidator("#this", null, null), card), Throws.ArgumentException);
        }

        private static bool Test(IValidator validator, object value) => validator.Validate(value, new ValidationErrors());

        private static XmlApplicationContext Start() => new(
            "file://~/Container/validation.xml",
            "file://~/Container/validation-collection.xml",
            "file://~/Container/validation-own.xml",
            "file://~/Container/validation-more.xml");

        private static string[] Errors(XmlApplicationContext context, string validator, object value)
        {
            var errors = new ValidationErrors();
            context.GetObject<IValidator>(validator).Validate(value, errors);
            return errors.Providers.SelectMany(errors.GetErrors)
                .Select(x => x.Parameters == null ? x.Id : $"{x.Id}({string.Join(",", x.Parameters)})").ToArray();
        }
    }
}
