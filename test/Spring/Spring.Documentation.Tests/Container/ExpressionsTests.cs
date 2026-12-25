using System.Dynamic;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core;
using Spring.Core.IO;
using Spring.Expressions;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Xml;
using Spring.Stereotype;

namespace Shop.Expressions
{
    public class Line
    {
        public string Product { get; set; }

        public decimal Price { get; set; }

        public int Count { get; set; }
    }

    public class Order
    {
        public string Customer { get; set; }

        public string Coupon { get; set; }

        public List<Line> Lines { get; set; } = [];
    }

    #region expressions-rule
    public class DiscountRule(string condition)
    {
        // Parsing is the slow part. Do it once.
        private readonly IExpression _condition = Expression.Parse(condition);

        public bool AppliesTo(Order order, decimal limit)
            => (bool) _condition.GetValue(order, new Dictionary<string, object> { ["limit"] = limit });
    }
    #endregion

    public class Prices
    {
        public decimal Net { get; set; }

        public decimal Gross { get; set; }
    }

    [Component]
    public class ScannedPrices
    {
        [Value("10m * 1.25m")]
        public decimal Gross { get; set; }
    }

    [Component]
    public class HalfPrices
    {
        [Value("@('Shop.Expressions.ScannedPrices').Gross / 2")]
        public decimal Gross { get; set; }
    }
}

namespace Shop.Tests
{
    using Shop.Expressions;

    public class ExpressionsTests
    {
        private static Order SomeOrder() => new()
        {
            Customer = "Ada",
            Lines =
            [
                new Line { Product = "book", Price = 12.5m, Count = 2 },
                new Line { Product = "coffee", Price = 7m, Count = 1 }
            ]
        };

        [Test]
        public void ReadAndWrite()
        {
            var order = SomeOrder();

            #region expressions-evaluate
            var total = Convert.ToDecimal(ExpressionEvaluator.GetValue(order, "Lines.!{Price * Count}.sum()"));
            ExpressionEvaluator.SetValue(order, "Lines[0].Count", 3);
            #endregion

            Assert.That(total, Is.EqualTo(32m));
            Assert.That(order.Lines[0].Count, Is.EqualTo(3));
        }

        [Test]
        public void TheSumOfNothingIsADouble() =>
            Assert.That(ExpressionEvaluator.GetValue(new Order(), "Lines.!{Price * Count}.sum()"), Is.TypeOf<double>().And.Zero);

        [Test]
        public void Rule()
        {
            var rule = new DiscountRule("Lines.!{Price * Count}.sum() > #limit and Coupon == null");

            Assert.That(rule.AppliesTo(SomeOrder(), 30m));
            Assert.That(rule.AppliesTo(SomeOrder(), 40m), Is.False);
        }

        [TestCase("Lines[0].Product", "book")]
        [TestCase("Customer.ToUpper()", "ADA")]
        [TestCase("Customer + ', ' + Lines.count()", "Ada, 2")]
        [TestCase("Coupon ?? 'none'", "none")]
        [TestCase("Lines.count() > 1 ? 'many' : 'one'", "many")]
        [TestCase("Lines.?{Price > 10}.count()", 1)]
        [TestCase("Lines.!{Product}[1]", "coffee")]
        [TestCase("T(System.Math).Max(1, 2)", 2)]
        [TestCase("DateTime.Today.Year > 2000", true)]
        [TestCase("customer", "Ada")]
        [TestCase("Lines[0].Price", 12.5)]
        [TestCase("Coupon == null ? 0 : 5", 0)]
        [TestCase("Lines.Count > 1 and !(Coupon != null)", true)]
        [TestCase("Customer matches '^A.*'", true)]
        [TestCase("Customer like 'A*' or Customer in {'Bo', 'Eve'}", true)]
        [TestCase("Lines.Count between {1, 5}", true)]
        [TestCase("Customer is T(string)", true)]
        public void Language(string expression, object value) =>
            Assert.That(ExpressionEvaluator.GetValue(SomeOrder(), expression), Is.EqualTo(value));

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/expressions.xml");

            Assert.That(context.GetObject<Prices>("book").Gross, Is.EqualTo(12.5m));
            Assert.That(context.GetObject<Prices>("sale").Net, Is.EqualTo(5m));
        }

        [Test]
        public void ValueAttribute()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(ScannedPrices));
            context.Refresh();

            Assert.That(context.GetObject<ScannedPrices>().Gross, Is.EqualTo(12.5m));
        }

        [Test]
        public void ValueAttributeDoesNotKnowItsContainer()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(ScannedPrices) || type == typeof(HalfPrices));

            // The container has the object, but the expression asks the one in App.config.
            try
            {
                var exception = Assert.Catch(() => context.Refresh());
                Assert.That(exception.GetBaseException(), Is.TypeOf<NoSuchObjectDefinitionException>());
            }
            finally
            {
                ContextRegistry.Clear();
            }
        }

        [Test]
        public void NoObjectToStartFromInXml()
        {
            var factory = new XmlObjectFactory(new StringResource(
                """
                <objects xmlns='http://www.springframework.net'>
                  <object id='book' type='Shop.Expressions.Prices, Shop'>
                    <property name='Net' value='10'/>
                    <property name='Gross' expression='Net * 2'/>
                  </object>
                </objects>
                """));

            Assert.That(() => factory.GetObject("book"), Throws.Exception.With.InnerException.TypeOf<NullValueInNestedPathException>());
        }

        [Test]
        public void Errors()
        {
            var order = SomeOrder();

            Assert.That(() => ExpressionEvaluator.GetValue(order, "1 +"), Throws.TypeOf<SyntaxErrorException>());
            Assert.That(() => ExpressionEvaluator.GetValue(order, "Nothing"), Throws.TypeOf<InvalidPropertyException>());
            Assert.That(() => ExpressionEvaluator.GetValue(order, "Coupon.Length"), Throws.TypeOf<NullValueInNestedPathException>());
            Assert.That(() => ExpressionEvaluator.GetValue(order, "Customer.Nothing()"), Throws.ArgumentException);
            Assert.That(() => ExpressionEvaluator.GetValue(order, "#limit"), Throws.TypeOf<NullReferenceException>());
            Assert.That(() => ExpressionEvaluator.GetValue(order, "#limit", new Dictionary<string, object>()), Throws.TypeOf<KeyNotFoundException>());
            Assert.That(() => ExpressionEvaluator.SetValue(order, "Lines[0].Count", "many"), Throws.TypeOf<TypeMismatchException>());
        }

        [Test]
        public void ExtensionMethodsAndProperties()
        {
            #region expressions-extension
            var variables = new Dictionary<string, object>();
            Expression.RegisterExtensionMethod("Gross", (decimal net, decimal rate) => net * (1 + rate), variables);
            var gross = ExpressionEvaluator.GetValue(10m, "Gross(0.25m)", variables); // 12.50
            #endregion
            Assert.That(gross, Is.EqualTo(12.5m));

            Expression.RegisterExtensionMethod<string>("Shout", "{|self, mark| $self.ToUpper() + $mark}", variables);
            Expression.RegisterExtensionProperty("Half", (int self) => self / 2, variables);
            Assert.That(ExpressionEvaluator.GetValue("hello", "Shout('!')", variables), Is.EqualTo("HELLO!"));
            Assert.That(ExpressionEvaluator.GetValue(42, "Half", variables), Is.EqualTo(21));
        }

        [Test]
        public void SuffixedIntegers() => Assert.That(ExpressionEvaluator.GetValue(null, "5L"), Is.EqualTo(5L).And.TypeOf<long>());

        [Test]
        public void DynamicObjects()
        {
            dynamic bag = new ExpandoObject();
            bag.Color = "blue";

            Assert.That((object) ExpressionEvaluator.GetValue(bag, "Color"), Is.EqualTo("blue"));
        }

        // A parsed expression is a singleton in most places, so several threads evaluate it at once.
        [Test]
        public void OneExpressionOnSeveralThreads()
        {
            var expression = Expression.Parse("Lines.!{Price * Count}.sum() * #factor");

            Parallel.For(0, 2000, i =>
            {
                var order = new Order { Lines = [new Line { Price = i, Count = 2 }] };
                Assert.That(expression.GetValue(order, new Dictionary<string, object> { ["factor"] = 3 }), Is.EqualTo(i * 6m));
            });
        }
    }
}
