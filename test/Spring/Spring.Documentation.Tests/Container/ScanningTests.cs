using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Stereotype;

namespace Shop.Scanning
{
    #region scanning-classes
    [Component]
    public class PriceList
    {
        public decimal PriceOf(string product) => product.Length;
    }

    [Service("orders")]
    public class OrderService
    {
        private readonly PriceList _prices;

        [Autowired]
        public OrderService(PriceList prices) => _prices = prices;

        public decimal Total(params string[] products) => products.Sum(_prices.PriceOf);
    }
    #endregion
}

namespace Shop.ScanningLimits
{
    [Component("twice")]
    public class First;

    [Component("twice")]
    public class Second;

    [Component]
    public abstract class AbstractService;

    [Component]
    public class BaseService;

    public class DerivedService : BaseService;

    public class SecondDerivedService : DerivedService;

    [Component]
    public interface IMarked;

    public class Marked : IMarked;

    [Component]
    [Lazy]
    public class LazyService;

    [Component("depending")]
    [DependsOn("twice")]
    public class DependingService;
}

namespace Shop.Tests
{
    using Shop.Scanning;
    using Shop.ScanningLimits;

    public class ScanningTests
    {
        [Test]
        public void Code()
        {
            #region scanning-program
            using var context = new CodeConfigApplicationContext();

            var scanner = new AssemblyObjectDefinitionScanner("Shop"); // Shop.dll
            scanner.WithIncludeFilter(type => type.Namespace == "Shop.Scanning");
            context.Scan(scanner);

            context.Refresh();
            #endregion

            Assert.That(context.GetObject<Shop.Scanning.OrderService>("orders").Total("tea", "book"), Is.EqualTo(7));
            Assert.That(context.GetObject("Shop.Scanning.PriceList"), Is.InstanceOf<PriceList>());
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/scanning.xml");

            Assert.That(context.GetObject<Shop.Scanning.OrderService>("orders").Total("tea", "book"), Is.EqualTo(7));
        }

        [Test]
        public void Types()
        {
            using var context = new CodeConfigApplicationContext();

            #region scanning-types
            var scanner = new AssemblyObjectDefinitionScanner(_ => false); // no file
            scanner.IncludeTypes([typeof(PriceList), typeof(OrderService)]);
            context.Scan(scanner);
            #endregion

            context.Refresh();
            Assert.That(context.GetObject<Shop.Scanning.OrderService>("orders"), Is.Not.Null);
        }

        [Test]
        public void WhatIsFound()
        {
            using var context = Scan(type => type.Namespace == "Shop.ScanningLimits");

            Assert.That(context.GetObject("twice"), Is.InstanceOf<First>().Or.InstanceOf<Second>());
            Assert.That(context.GetObjectNames<BaseService>(), Is.EquivalentTo(new[]
            {
                "Shop.ScanningLimits.BaseService", "Shop.ScanningLimits.DerivedService", "Shop.ScanningLimits.SecondDerivedService"
            }));
            Assert.That(context.GetObjectNames<AbstractService>(), Is.Empty);
            Assert.That(context.GetObjectNames<IMarked>(), Is.Empty);
            Assert.That(context.ObjectFactory.GetObjectDefinition("Shop.ScanningLimits.LazyService").IsLazyInit, Is.True);
            Assert.That(context.ObjectFactory.GetObjectDefinition("depending").DependsOn, Is.Null.Or.Empty);
        }

        [Test]
        public void NothingFoundIsNoError()
        {
            using var context = Scan(_ => false);

            Assert.That(context.GetObjectNames<PriceList>(), Is.Empty);
        }

        [Test]
        public void MisspeltFilters()
        {
            using var context = new XmlApplicationContext("file://~/Container/scanning-mistakes.xml");

            // Neither the include filter nor the exclude filter names a type that exists.
            Assert.That(context.GetObjectNames<BaseService>(), Has.Count.EqualTo(3));
        }

        [TestCase("scanning-attribute.xml", "Shop.ScanningLimits.LazyService")]
        [TestCase("scanning-assignable.xml", "Shop.ScanningLimits.DerivedService")]
        public void XmlFilters(string file, string name)
        {
            using var context = new XmlApplicationContext("file://~/Container/" + file);

            Assert.That(context.GetObjectDefinitionNames().Where(x => x.StartsWith("Shop.")), Is.EqualTo(new[] { name }));
        }

        private static CodeConfigApplicationContext Scan(Func<Type, bool> filter)
        {
            var context = new CodeConfigApplicationContext();
            var scanner = new AssemblyObjectDefinitionScanner("Shop");
            scanner.WithIncludeFilter(filter);
            context.Scan(scanner);
            context.Refresh();
            return context;
        }
    }
}
