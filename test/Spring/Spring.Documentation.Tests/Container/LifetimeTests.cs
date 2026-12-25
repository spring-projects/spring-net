using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Support;

namespace Shop.Lifetimes
{
    public class Basket;

    public class Connection : IDisposable
    {
        [PostConstruct]
        public void Open() => Console.WriteLine("opened");

        public void Dispose() => Console.WriteLine("disposed");
    }

    public class PriceList
    {
        public PriceList() => Console.WriteLine("price list loaded");
    }

    public class Checkout(Func<Basket> newBasket)
    {
        public Basket Start() => newBasket();
    }

    [Configuration]
    public class LifetimeConfiguration
    {
        [ObjectDef]
        public virtual Basket SharedBasket() => new();

        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual Basket Basket() => new();

        [ObjectDef]
        public virtual Connection Connection() => new();

        [ObjectDef, Lazy]
        public virtual PriceList PriceList() => new();

        // Each call of the prototype's method goes to the container, so the delegate makes a new object each time.
        [ObjectDef]
        public virtual Checkout Checkout() => new(Basket);
    }

    public abstract class XmlCheckout
    {
        public abstract Basket NewBasket();
    }
}

namespace Shop.Tests
{
    using Shop.Lifetimes;

    public class LifetimeTests
    {
        [Test]
        public void Code() => Check(() =>
        {
            var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(LifetimeConfiguration));
            context.Refresh();
            return context;
        }, context => context.GetObject<Checkout>().Start());

        [Test]
        public void Xml() => Check(
            () => new XmlApplicationContext("file://Container/lifetimes.xml"),
            context => context.GetObject<XmlCheckout>().NewBasket());

        private static void Check(Func<IConfigurableApplicationContext> start, Func<IApplicationContext, Basket> newBasket)
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = start();
                Assert.That(Twice(() => context.GetObject("SharedBasket")), Is.EqualTo(1));
                Assert.That(Twice(() => context.GetObject("Basket")), Is.EqualTo(2));
                Assert.That(Twice(() => newBasket(context)), Is.EqualTo(2));
                context.GetObject("PriceList");
            });

            Assert.That(output, Is.EqualTo(new[] { "opened", "price list loaded", "disposed" }));
        }

        // How many objects two calls give.
        private static int Twice(Func<object> get) => ReferenceEquals(get(), get()) ? 1 : 2;
    }
}
