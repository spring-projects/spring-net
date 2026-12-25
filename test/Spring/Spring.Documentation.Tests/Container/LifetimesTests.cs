using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Support;
using Spring.Stereotype;

namespace Shop.Baskets;

public class Basket : IDisposable
{
    public void Dispose() => Console.WriteLine("basket disposed");
}

public class PriceList;

public class TaxTable
{
    public TaxTable() => Console.WriteLine("tax table created");
}

#region lifetimes-func-class
public class Checkout(Func<Basket> newBasket)
{
    public Basket Start() => newBasket();
}
#endregion

#region lifetimes-code
[Configuration]
public class BasketConfiguration
{
    [ObjectDef] // a singleton
    public virtual PriceList PriceList() => new PriceList();

    [ObjectDef, Scope(ObjectScope.Prototype)]
    public virtual Basket Basket() => new Basket();

    [ObjectDef, Lazy]
    public virtual TaxTable TaxTable() => new TaxTable();
}
#endregion

[Configuration]
public class CheckoutConfiguration : BasketConfiguration
{
    #region lifetimes-func
    [ObjectDef]
    public virtual Checkout Checkout() => new Checkout(Basket);
    #endregion

    [ObjectDef]
    public virtual Checkout WrongCheckout()
    {
        var basket = Basket();
        return new Checkout(() => basket);
    }
}

#region lifetimes-lookup-class
public abstract class XmlCheckout
{
    protected abstract Basket NewBasket();

    public Basket Start() => NewBasket();
}
#endregion

[Component("scanned"), Scope(ObjectScope.Prototype)]
public class ScannedBasket;

[Configuration]
public class SessionConfiguration
{
    [ObjectDef, Scope(ObjectScope.Session)]
    public virtual PriceList PriceList() => new();
}

public class LifetimesTests
{
    [Test]
    public void Code() => Check(() => Start(typeof(BasketConfiguration)), "PriceList", "Basket", "TaxTable");

    [Test]
    public void Xml() => Check(() => new XmlApplicationContext("file://~/Container/lifetimes.xml"), "priceList", "basket", "taxTable");

    private static void Check(Func<IConfigurableApplicationContext> start, string singleton, string prototype, string lazy)
    {
        var output = Tests.ConsoleOutput.Of(() =>
        {
            using var context = start();
            Assert.That(GivesOneObject(() => context.GetObject(singleton)), Is.True);
            Assert.That(GivesOneObject(() => context.GetObject(prototype)), Is.False);
            Console.WriteLine("started");
            Assert.That(GivesOneObject(() => context.GetObject(lazy)), Is.True);
        });

        // The baskets are not disposed.
        Assert.That(output, Is.EqualTo(new[] { "started", "tax table created" }));
    }

    [Test]
    public void NewBasketInASingleton()
    {
        using var context = Start(typeof(CheckoutConfiguration));

        var checkout = context.GetObject<Checkout>("Checkout");
        Assert.That(GivesOneObject(() => checkout.Start()), Is.False);

        var wrong = context.GetObject<Checkout>("WrongCheckout");
        Assert.That(GivesOneObject(() => wrong.Start()), Is.True);
    }

    [Test]
    public void NewBasketInASingletonFromXml()
    {
        using var context = new XmlApplicationContext("file://~/Container/lifetimes.xml");

        var checkout = context.GetObject<XmlCheckout>();
        Assert.That(GivesOneObject(() => checkout.Start()), Is.False);
    }

    [Test]
    public void ScannedClass()
    {
        using var context = Start(typeof(ScannedBasket));

        Assert.That(GivesOneObject(() => context.GetObject("scanned")), Is.False);
    }

    [Test]
    public void SessionWithoutAWebApplicationIsASingleton()
    {
        using var context = Start(typeof(SessionConfiguration));

        Assert.That(GivesOneObject(() => context.GetObject("PriceList")), Is.True);
    }

    private static bool GivesOneObject(Func<object> get) => ReferenceEquals(get(), get());

    private static CodeConfigApplicationContext Start(Type type)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(x => x == type);
        context.Refresh();
        return context;
    }
}
