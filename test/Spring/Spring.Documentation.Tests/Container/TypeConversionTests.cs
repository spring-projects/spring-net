using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core;
using Spring.Core.IO;
using Spring.Core.TypeConversion;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Stereotype;

namespace Shop.Conversion
{
    #region type-conversion-converter
    [TypeConverter(typeof(MoneyConverter))]
    public class Money(decimal amount, string currency)
    {
        public decimal Amount => amount;

        public string Currency => currency;
    }

    // Reads text such as "12.50 EUR".
    public class MoneyConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
            => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            var parts = ((string) value).Split(' ');
            return new Money(decimal.Parse(parts[0], CultureInfo.InvariantCulture), parts[1]);
        }
    }
    #endregion

    public class Checkout
    {
        public Money Shipping { get; set; }

        public TimeSpan Timeout { get; set; }

        public DayOfWeek[] ClosedOn { get; set; }
    }

    [Component]
    public class QuotedTimeout
    {
        [Value("'30s'")]
        public TimeSpan Timeout { get; set; }
    }

    [Component]
    public class BareTimeout
    {
        [Value("30s")]
        public TimeSpan Timeout { get; set; }
    }

    public class Weight(decimal grams)
    {
        public decimal Grams => grams;
    }

    public class WeightConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) => sourceType == typeof(string);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value) =>
            new Weight(decimal.Parse((string) value, CultureInfo.InvariantCulture));
    }
}

namespace Shop.Tests
{
    using Shop.Conversion;

    public class TypeConversionTests
    {
        private CultureInfo _culture;

        [SetUp]
        public void KeepCulture() => _culture = CultureInfo.CurrentCulture;

        [TearDown]
        public void ResetCulture() => CultureInfo.CurrentCulture = _culture;

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/type-conversion.xml");
            var checkout = context.GetObject<Checkout>("checkout");

            Assert.That((checkout.Shipping.Amount, checkout.Shipping.Currency), Is.EqualTo((12.5m, "EUR")));
            Assert.That(checkout.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(checkout.ClosedOn, Is.EqualTo(new[] { DayOfWeek.Saturday, DayOfWeek.Sunday }));

            Assert.That(() => context.GetObject("broken"), Throws.TypeOf<ObjectCreationException>().With.Message.Contains(
                "Cannot convert property value of type [System.String] to required type [System.TimeSpan] for property 'Timeout'"));
        }

        [Test]
        public void TextInAValueAttributeNeedsQuotes()
        {
            Assert.That(Scan<QuotedTimeout>().Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(() => Scan<BareTimeout>(), Throws.TypeOf<ObjectCreationException>());
        }

        private static T Scan<T>()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(T));
            context.Refresh();
            return context.GetObject<T>();
        }

        [Test]
        public void RegisterForAClassYouDoNotOwn()
        {
            Assert.That(() => Convert<Weight>("200"), Throws.TypeOf<TypeMismatchException>());

            #region type-conversion-register
            TypeConverterRegistry.RegisterConverter(typeof(Weight), new WeightConverter());
            #endregion

            Assert.That(Convert<Weight>("200").Grams, Is.EqualTo(200));
        }

        [Test]
        public void BuiltIn()
        {
            Assert.That(Convert<TimeSpan>("5s"), Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(Convert<TimeSpan>("100ms"), Is.EqualTo(TimeSpan.FromMilliseconds(100)));
            Assert.That(Convert<TimeSpan>("5"), Is.EqualTo(TimeSpan.FromDays(5)));
            Assert.That(Convert<Uri>("http://localhost/"), Is.EqualTo(new Uri("http://localhost/")));
            Assert.That(Convert<Type>("System.Int32"), Is.EqualTo(typeof(int)));
            Assert.That(Convert<Guid>("6b3f1760-0000-0000-0000-000000000000"), Is.EqualTo(new Guid("6b3f1760-0000-0000-0000-000000000000")));
            Assert.That(Convert<IResource>("file://~/objects.xml"), Is.TypeOf<FileSystemResource>());
            Assert.That(Convert<int?>(""), Is.Null);
            Assert.That(Convert<string[]>("a, b"), Is.EqualTo(new[] { "a", " b" }), "not trimmed");
            Assert.That(Convert<int[]>("1, 2"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(() => Convert<IList<string>>("a,b"), Throws.TypeOf<TypeMismatchException>());
        }

        [Test]
        public void Colors()
        {
            Assert.That(Convert<Color>("255,0,0"), Is.EqualTo(Color.FromArgb(255, 0, 0)));
#if NETFRAMEWORK
            Assert.That(Convert<Color>("Red"), Is.EqualTo(Color.Red));
#else
            Assert.That(() => Convert<Color>("Red"), Throws.TypeOf<TypeMismatchException>());
#endif
        }

#if NET
        [Test]
        public void TypesOfModernDotNet() => Assert.That(Convert<DateOnly>("2026-12-25"), Is.EqualTo(new DateOnly(2026, 12, 25)));
#endif

        // The current culture is tried first, then the invariant one.
        [TestCase("en-US", 2)]
        [TestCase("en-GB", 3)]
        public void Dates(string culture, int month)
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture, useUserOverride: false);

            Assert.That(Convert<DateTime>("02/03/2026").Month, Is.EqualTo(month));
            Assert.That(Convert<DateTime>("2026-02-03").Month, Is.EqualTo(2));
        }

        [TestCase("en-US")]
        [TestCase("de-DE")]
        public void NumbersWithAPoint(string culture)
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture, useUserOverride: false);

            Assert.That(Convert<decimal>("1.5"), Is.EqualTo(1.5m));
        }

        private static T Convert<T>(string text) => (T) TypeConversionUtils.ConvertValueIfNecessary(typeof(T), text, "property");
    }
}
