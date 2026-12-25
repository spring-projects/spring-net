using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Stereotype;

namespace Shop.Injection
{
    public interface IClock
    {
        string Now();
    }

    public class FixedClock : IClock
    {
        public string Now() => "12:00";
    }

    public class ReceiptPrinter(IClock clock, int maxLines)
    {
        public string Describe() => $"clock={clock.Now()} maxLines={maxLines}";
    }

    [Configuration]
    public class InjectionConfiguration
    {
        [ObjectDef]
        public virtual IClock Clock() => new FixedClock();

        // Calling another [ObjectDef] method gives the container's object, not a second one.
        [ObjectDef]
        public virtual ReceiptPrinter ReceiptPrinter() => new(Clock(), 10);

        // An [ObjectDef] method cannot have parameters. What comes from elsewhere is injected into the class.
        [Autowired]
        public IClock InjectedClock { get; set; }

        [ObjectDef]
        public virtual ReceiptPrinter LongReceiptPrinter() => new(InjectedClock, 20);
    }
}

namespace Shop.Injection.Scanned
{
    [Component]
    public class SystemClock : IClock
    {
        public string Now() => "system";
    }

    [Component, Qualifier("utc")]
    public class UtcClock : IClock
    {
        public string Now() => "utc";
    }

    [Service("report")]
    public class ReportService
    {
        private readonly IClock _clock;

        [Autowired]
        public ReportService([Qualifier("utc")] IClock clock) => _clock = clock;

        [Value("${report.title}")]
        public string Title { get; set; }

        public string Describe() => $"{Title} at {_clock.Now()}";
    }

    [Configuration]
    public class SettingsConfiguration
    {
        // [Value("${...}")] needs PropertyPlaceholderConfigurer: VariablePlaceholderConfigurer only rewrites object definitions.
        [ObjectDef]
        public virtual PropertyPlaceholderConfigurer Settings() =>
            new() { Properties = new() { ["report.title"] = "Daily report" } };
    }
}

namespace Shop.Tests
{
    using Shop.Injection;
    using Shop.Injection.Scanned;

    public class InjectionTests
    {
        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(InjectionConfiguration));
            context.Refresh();

            Assert.That(context.GetObject<ReceiptPrinter>("ReceiptPrinter").Describe(), Is.EqualTo("clock=12:00 maxLines=10"));
            Assert.That(context.GetObject<ReceiptPrinter>("LongReceiptPrinter").Describe(), Is.EqualTo("clock=12:00 maxLines=20"));
        }

        [Test]
        public void Attributes()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type.Namespace == "Shop.Injection.Scanned");
            context.Refresh();

            Assert.That(context.GetObject<ReportService>("report").Describe(), Is.EqualTo("Daily report at utc"));
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://Container/injection.xml");

            Assert.That(context.GetObject<ReceiptPrinter>("receiptPrinter").Describe(), Is.EqualTo("clock=12:00 maxLines=10"));
            Assert.That(context.GetObject<ReceiptPrinter>("autowired").Describe(), Is.EqualTo("clock=12:00 maxLines=20"));
        }
    }
}
