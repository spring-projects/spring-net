using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;

namespace Shop.Extending
{
    #region extend-object
    public interface ICurrencyAware
    {
        string Currency { set; }
    }

    public class CurrencyPostProcessor(string currency) : IObjectPostProcessor
    {
        // After the properties are set, before the init method.
        public object PostProcessBeforeInitialization(object instance, string name)
        {
            if (instance is ICurrencyAware aware)
            {
                aware.Currency = currency;
            }

            return instance;
        }

        // After the init method.
        public object PostProcessAfterInitialization(object instance, string objectName) => instance;
    }
    #endregion

    public class PriceList : ICurrencyAware
    {
        public string Currency { get; set; }
    }

    #region extend-configuration
    [Configuration]
    public class ShopConfiguration
    {
        [ObjectDef]
        public virtual CurrencyPostProcessor Currency() => new CurrencyPostProcessor("EUR");

        [ObjectDef]
        public virtual PriceList PriceList() => new PriceList();
    }
    #endregion

    #region extend-factory
    public class LazyReports : IObjectFactoryPostProcessor
    {
        public void PostProcessObjectFactory(IConfigurableListableObjectFactory factory)
        {
            foreach (var name in factory.GetObjectDefinitionNames())
            {
                if (name.EndsWith("Report") && factory.GetObjectDefinition(name) is IConfigurableObjectDefinition definition)
                {
                    definition.IsLazyInit = true;
                }
            }
        }
    }
    #endregion

    public class Report
    {
        public Report() => Console.WriteLine("report created");
    }

    [Configuration]
    public class ReportConfiguration
    {
        [ObjectDef]
        public virtual LazyReports LazyReports() => new LazyReports();

        [ObjectDef]
        public virtual Report SalesReport() => new Report();
    }

    public class NamedPostProcessor(string name, int order) : IObjectPostProcessor, IOrdered
    {
        public int Order => order;

        public object PostProcessBeforeInitialization(object instance, string objectName) => instance;

        public object PostProcessAfterInitialization(object instance, string objectName)
        {
            if (instance is Report)
            {
                Console.WriteLine(name);
            }

            return instance;
        }
    }

    [Configuration]
    public class OrderConfiguration
    {
        [ObjectDef]
        public virtual NamedPostProcessor First() => new("defined first", 2);

        [ObjectDef]
        public virtual NamedPostProcessor Second() => new("defined second", 1);

        [ObjectDef]
        public virtual Report Report() => new();
    }

    public class NullPostProcessor : IObjectPostProcessor
    {
        public object PostProcessBeforeInitialization(object instance, string name) => instance is Report ? null : instance;

        public object PostProcessAfterInitialization(object instance, string objectName) => instance;
    }

    [Configuration]
    public class NullConfiguration
    {
        [ObjectDef]
        public virtual NullPostProcessor PostProcessor() => new();

        [ObjectDef]
        public virtual Report Report() => new();
    }

    [Configuration]
    public class OneClassForBoth
    {
        [Autowired]
        public Report Report { get; set; }

        [ObjectDef]
        public virtual CurrencyPostProcessor Currency() => new("EUR");
    }

    [Configuration]
    public class ReportOnlyConfiguration
    {
        [ObjectDef]
        public virtual Report Report() => new();
    }

    public class PriceListFactory : IFactoryObject
    {
        public object GetObject() => new PriceList();

        public Type ObjectType => typeof(PriceList);

        public bool IsSingleton => true;
    }

    [Configuration]
    public class FactoryConfiguration
    {
        [ObjectDef]
        public virtual CurrencyPostProcessor Currency() => new("EUR");

        [ObjectDef]
        public virtual PriceListFactory PriceList() => new();
    }
}

namespace Shop.Tests
{
    using Shop.Extending;

    public class ExtendTests
    {
        [Test]
        public void Code()
        {
            using var context = Start(typeof(ShopConfiguration));

            Assert.That(context.GetObject<PriceList>().Currency, Is.EqualTo("EUR"));
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/extend.xml");

            Assert.That(context.GetObject<PriceList>().Currency, Is.EqualTo("EUR"));
        }

        [Test]
        public void ChangeDefinitions()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = Start(typeof(ReportConfiguration));
                Console.WriteLine("started");
                context.GetObject("SalesReport");
            });

            Assert.That(output, Is.EqualTo(new[] { "started", "report created" }));
        }

        [Test]
        public void ObjectPostProcessorsIgnoreOrder()
        {
            var output = ConsoleOutput.Of(() => Start(typeof(OrderConfiguration)).Dispose());

            Assert.That(output, Is.EqualTo(new[] { "report created", "defined first", "defined second" }));
        }

        [Test]
        public void ReturningNullStopsTheStart() =>
            Assert.That(() => Start(typeof(NullConfiguration)), Throws.TypeOf<ObjectCreationException>().With.Message.Contains("returned null"));

        [Test]
        public void WhatAFactoryMakesOnlyGetsTheSecondCall()
        {
            using var context = Start(typeof(FactoryConfiguration));

            Assert.That(context.GetObject<PriceList>().Currency, Is.Null);
        }

        [Test]
        public void AutowiredStaysEmptyInTheClassOfThePostProcessor()
        {
            using var context = Start(typeof(OneClassForBoth), typeof(ReportOnlyConfiguration));

            Assert.That(context.GetObject<OneClassForBoth>().Report, Is.Null);
        }

        private static CodeConfigApplicationContext Start(params Type[] configurations)
        {
            var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(configurations.Contains);
            context.Refresh();
            return context;
        }
    }
}
