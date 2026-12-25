using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Core;
using Spring.Core.TypeResolution;
using Spring.Expressions;
using Spring.Expressions.Processors;

namespace Shop.ExpressionLanguage
{
    public enum OrderStatus
    {
        New,
        Paid
    }

    public class Customer
    {
        public string Name { get; set; }

        public string City { get; set; }
    }

    public class Line
    {
        public string Product { get; set; }

        public decimal Price { get; set; }

        public int Count { get; set; }
    }

    public class Order
    {
        public Customer Customer { get; set; }

        public OrderStatus Status { get; set; }

        public DateTime Placed { get; set; }

        public string Coupon { get; set; }

        public string[] Tags { get; set; }

        public Dictionary<string, string> Addresses { get; set; }

        public HashSet<string> Seen { get; } = ["web"];

        public List<Line> Lines { get; set; }

        public string Like { get; set; } = "tea";

        public List<int> Numbers { get; set; } = [1];

        // The same name as in Line.
        public int Count => 99;

        private int _version = 7;

        public int Version() => _version;

        public bool HasProduct(string name) => Lines.Any(line => line.Product == name);
    }

    #region expression-collections-processor
    public class MedianProcessor : ICollectionProcessor
    {
        public object Process(ICollection source, object[] args)
        {
            var sorted = source.Cast<decimal>().OrderBy(value => value).ToList();
            var middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.ExpressionLanguage;

    public class ExpressionLanguageTests
    {
        private static Order SomeOrder()
        {
            #region expression-language-order
            var order = new Order
            {
                Customer = new Customer { Name = "Ada", City = "Oslo" },
                Status = OrderStatus.Paid,
                Placed = new DateTime(2026, 3, 1),
                Coupon = null,
                Tags = ["gift", "fast"],
                Addresses = new Dictionary<string, string> { ["home"] = "Main Street 1" },
                Lines =
                [
                    new Line { Product = "book", Price = 12.5m, Count = 2 },
                    new Line { Product = "coffee", Price = 7m, Count = 1 }
                ]
            };
            #endregion

            return order;
        }

        // Every row of a table with the columns "Expression" and "Result", in both pages about expressions.
        public static IEnumerable<TestCaseData> Rows() =>
            from page in new[] { "expression-language", "expression-collections" }
            from Match row in Regex.Matches(ReferencePage.Read(page), @"^\| `(?<expression>[^`]+)` \| `(?<result>[^`]+)` \|", RegexOptions.Multiline)
            select new TestCaseData(row.Groups["expression"].Value, row.Groups["result"].Value).SetArgDisplayNames(page, row.Groups["expression"].Value);

        [TestCaseSource(nameof(Rows))]
        public void Row(string expression, string result)
        {
            string actual;
            try
            {
                var variables = new Dictionary<string, object> { ["limit"] = 30m };
                actual = Text(ExpressionEvaluator.GetValue(SomeOrder(), expression, variables));
            }
            catch (Exception exception)
            {
                actual = exception.GetType().Name;
            }

            Assert.That(actual, Is.EqualTo(result));
        }

        // A value as C# writes it.
        private static string Text(object value) => value switch
        {
            null => "null",
            string text => $"\"{text}\"",
            char character => $"'{character}'",
            bool flag => flag ? "true" : "false",
            long number => number + "L",
            decimal number => number.ToString(CultureInfo.InvariantCulture) + "m",
            double number when number % 1 == 0 => number.ToString("0.0", CultureInfo.InvariantCulture),
            Enum name => $"{name.GetType().Name}.{name}",
            DateTime time => time.ToString(time.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            IDictionary map => "{" + string.Join(", ", map.Keys.Cast<object>().Select(key => $"{Text(key)}: {Text(map[key])}")) + "}",
            IEnumerable items => "{" + string.Join(", ", items.Cast<object>().Select(Text)) + "}",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };

        [Test]
        public void Variables()
        {
            var order = SomeOrder();

            #region expression-language-variables
            var variables = new Dictionary<string, object> { ["limit"] = 30m };
            var large = ExpressionEvaluator.GetValue(order, "Lines[0].Price > #limit", variables); // false
            #endregion

            Assert.That(large, Is.False);
            Assert.That(() => ExpressionEvaluator.GetValue(order, "#limit"), Throws.TypeOf<NullReferenceException>());
            Assert.That(() => ExpressionEvaluator.GetValue(order, "#Limit", variables), Throws.TypeOf<KeyNotFoundException>());
            Assert.That(ExpressionEvaluator.GetValue(order, "(#x = 2; #x * 3)", variables), Is.EqualTo(6));
            Assert.That(variables["x"], Is.EqualTo(2));
        }

        [Test]
        public void TypeNames()
        {
            #region expression-language-types
            TypeRegistry.RegisterType("OrderStatus", typeof(OrderStatus));
            var paid = ExpressionEvaluator.GetValue(SomeOrder(), "Status == OrderStatus.Paid"); // true
            #endregion

            Assert.That(paid, Is.True);
            Assert.That(ExpressionEvaluator.GetValue(null, "T(Shop.ExpressionLanguage.OrderStatus, Shop).New"), Is.EqualTo(OrderStatus.New));
            Assert.That(ExpressionEvaluator.GetValue(null, "new Shop.ExpressionLanguage.Line(Product = 'tea', Count = 3).Count"), Is.EqualTo(3));
        }

        [Test]
        public void ObjectsOfTheContainer()
        {
            using var context = new StaticApplicationContext();
            context.Name = "expression-language";
            context.ObjectFactory.RegisterSingleton("customer", new Customer { Name = "Bo" });
            ContextRegistry.Clear();
            ContextRegistry.RegisterContext(context);
            try
            {
                Assert.That(ExpressionEvaluator.GetValue(null, "@(customer).Name"), Is.EqualTo("Bo"));
                Assert.That(ExpressionEvaluator.GetValue(null, "@('expression-language':customer).Name"), Is.EqualTo("Bo"));
            }
            finally
            {
                ContextRegistry.Clear();
            }

            Assert.That(() => ExpressionEvaluator.GetValue(null, "@('expression-language':customer)"), Throws.TypeOf<ApplicationContextException>());
        }

        // `matches` keeps the first pattern of a parsed expression, `like` does not.
        [Test]
        public void PatternsFromVariables()
        {
            static object[] Evaluate(string text)
            {
                var expression = Expression.Parse(text);
                return new[] { "A.*", "B.*" }
                    .Select(pattern => expression.GetValue("Ada", new Dictionary<string, object> { ["pattern"] = pattern }))
                    .ToArray();
            }

            Assert.That(Evaluate("#this matches #pattern"), Is.EqualTo(new[] { true, true }));
            Assert.That(Evaluate("T(System.Text.RegularExpressions.Regex).IsMatch(#this, #pattern)"), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void NumbersAndDatesInTextFollowTheCulture()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("fi-FI");
            try
            {
                Assert.That(ExpressionEvaluator.GetValue(null, "'x' + 1.5"), Is.EqualTo("x1,5"));
                Assert.That(ExpressionEvaluator.GetValue(null, "date('1.2.2026').Month"), Is.EqualTo(2));
                Assert.That(ExpressionEvaluator.GetValue(null, "date('2026-02-01').Month"), Is.EqualTo(2));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [TestCase("th-TH")]
        [TestCase("fa-IR")]
        public void OtherCalendarsReadAnotherYear(string name)
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
            try
            {
                Assert.That(ExpressionEvaluator.GetValue(null, "date('2026-03-01').Year"), Is.Not.EqualTo(2026));
                Assert.That(ExpressionEvaluator.GetValue(null, "date('01.03.2026', 'dd.MM.yyyy').Year"), Is.EqualTo(2026));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        // The thread has the 1 MB that a thread has by default on Windows.
        [Test]
        public void NestingEndsInAnException()
        {
            static object Evaluate(string expression)
            {
                object result = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        result = ExpressionEvaluator.GetValue(null, expression);
                    }
                    catch (Exception exception)
                    {
                        result = exception.GetType();
                    }
                }, 1024 * 1024);
                thread.Start();
                thread.Join();
                return result;
            }

            static string Parentheses(int count) => new string('(', count) + "1" + new string(')', count);

            Assert.That(Evaluate(Parentheses(50)), Is.EqualTo(1));
            Assert.That(Evaluate(Parentheses(3000)), Is.EqualTo(typeof(SyntaxErrorException)));
            Assert.That(Evaluate("1" + string.Concat(Enumerable.Repeat("+1", 100))), Is.EqualTo(101));
            Assert.That(Evaluate("1" + string.Concat(Enumerable.Repeat("+1", 50_000))), Is.EqualTo(typeof(InsufficientExecutionStackException)));
        }

        [Test]
        public void Functions()
        {
            var order = SomeOrder();

            #region expression-collections-lambda
            var variables = new Dictionary<string, object>();
            Expression.RegisterFunction("total", "{|line| $line.Price * $line.Count}", variables);
            var totals = ExpressionEvaluator.GetValue(order, "Lines.!{#total(#this)}", variables); // {25.0m, 7m}
            #endregion

            Assert.That(totals, Is.EqualTo(new[] { 25m, 7m }));

            #region expression-collections-delegate
            variables["round"] = (Func<decimal, decimal>) Math.Ceiling;
            var rounded = ExpressionEvaluator.GetValue(order, "#round(Lines[0].Price)", variables); // 13m
            #endregion

            Assert.That(rounded, Is.EqualTo(13m));

            Assert.That(ExpressionEvaluator.GetValue(null, "(#max = {|x, y| $x > $y ? $x : $y}; #max(5, 25))", variables), Is.EqualTo(25));
            Assert.That(ExpressionEvaluator.GetValue(null, "(#fact = {|n| $n <= 1 ? 1 : $n * #fact($n - 1)}; #fact(5))", variables), Is.EqualTo(120));
            Assert.That(() => ExpressionEvaluator.GetValue(null, "#max(1)", variables), Throws.InvalidOperationException);
            Assert.That(() => ExpressionEvaluator.GetValue(null, "#x = {|n| $n}"), Throws.InvalidOperationException);
        }

        [Test]
        public void OrderByLambda()
        {
            var products = ExpressionEvaluator.GetValue(SomeOrder(), "Lines.orderBy({|a, b| $b.Price.CompareTo($a.Price)}).!{Product}");
            Assert.That(products, Is.EqualTo(new[] { "book", "coffee" }));
        }

        // What the text beside the tables says.
        [TestCase("Coupon.sum()", "NullReferenceException")]
        [TestCase("Coupon.min()", "NullReferenceException")]
        [TestCase("Coupon.sort()", "null")]
        [TestCase("Coupon.distinct()", "null")]
        [TestCase("Coupon.convert(int)", "null")]
        [TestCase("Lines[0].Price in {7, 12.5m}", "true")]
        [TestCase("Coupon like '*'", "false")]
        [TestCase("'' like '*'", "false")]
        [TestCase("Seen.^{true}", "\"web\"")]
        [TestCase("Seen.${true}", "ArgumentException")]
        [TestCase("Seen.!{#this}.${true}", "\"web\"")]
        [TestCase("({1, 2} + {3})[0]", "InvalidPropertyException")]
        [TestCase("1 in ({1, 2} + {3})", "ArgumentException")]
        [TestCase("1 in ({1, 2} + {3}).!{#this}", "true")]
        [TestCase("Lines.orderBy('Price * #limit')", "InvalidOperationException")]
        [TestCase("Lines.orderBy({|a, b| $a.Price.CompareTo($b.Price * #limit)})", "InvalidOperationException")]
        [TestCase("Lines[0].(1; Count)", "2")]
        [TestCase("Lines[0].(1; {Count})", "{99}")]
        [TestCase("Lines[0].(1; #this.Count)", "99")]
        [TestCase("(Numbers = {5}; Numbers)", "{1, 5}")]
        [TestCase("(Tags = {'new'}; Tags)", "{\"new\"}")]
        public void BesideTheTables(string expression, string result) => Row(expression, result);

        [Test]
        public void OwnProcessor()
        {
            var order = SomeOrder();

            #region expression-collections-processor-use
            var variables = new Dictionary<string, object> { ["median"] = new MedianProcessor() };
            var median = ExpressionEvaluator.GetValue(order, "Lines.!{Price}.median()", variables); // 9.75m
            #endregion

            Assert.That(median, Is.EqualTo(9.75m));
            Assert.That(ExpressionEvaluator.GetValue(null, "{1m, 5m, 2m}.median()", variables), Is.EqualTo(2m));
        }
    }
}
