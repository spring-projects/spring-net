using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Stereotype;

namespace Shop.Autowiring;

#region autowiring-qualifier
public interface IPayments;

[Component, Qualifier("card")]
public class CardPayments : IPayments;

[Component, Qualifier("invoice")]
public class InvoicePayments : IPayments;

[Component]
public class Checkout
{
    [Autowired]
    public Checkout([Qualifier("invoice")] IPayments payments)
        => Payments = payments;

    public IPayments Payments { get; }
}
#endregion

[Component]
public class PaymentOverview
{
    [Autowired]
    public PaymentOverview(IList<IPayments> all, IPayments[] array, IDictionary<string, IPayments> byName)
    {
        All = all;
        Array = array;
        ByName = byName;
    }

    public IList<IPayments> All { get; }

    public IPayments[] Array { get; }

    public IDictionary<string, IPayments> ByName { get; }

    [Autowired(Required = false)]
    public OrderService Orders { get; set; }

    [Autowired]
    private IApplicationContext Context { get; set; }

    public bool HasContext => Context != null;
}

[Component]
public class WithoutAttribute(IPayments payments)
{
    public IPayments Payments => payments;
}

[Component]
public class NeedsPayments
{
    [Autowired]
    public IPayments Payments { get; set; }
}

[Configuration]
public class PaymentConfiguration
{
    [ObjectDef]
    public virtual IPayments Card() => new CardPayments();

    [ObjectDef]
    public virtual IPayments Invoice() => new InvoicePayments();
}

[Configuration]
public class QualifiedPaymentConfiguration
{
    #region autowiring-qualifier-method
    [ObjectDef, Qualifier("card")]
    public virtual IPayments ByCard() => new CardPayments();

    [ObjectDef, Qualifier("invoice")]
    public virtual IPayments ByInvoice() => new InvoicePayments();
    #endregion
}

[Configuration]
public class LowerCasePaymentConfiguration
{
    [ObjectDef]
    public virtual IPayments card() => new CardPayments();

    [ObjectDef]
    public virtual IPayments invoice() => new InvoicePayments();
}

[Configuration]
public class QualifierAndNameConfiguration
{
    [ObjectDef, Qualifier("invoice")]
    public virtual IPayments Special() => new InvoicePayments();

    [ObjectDef]
    public virtual IPayments invoice() => new InvoicePayments();
}

#region autowiring-name
[Configuration]
[Import(typeof(PaymentConfiguration))] // defines Card() and Invoice()
public class CheckoutConfiguration
{
    [Autowired]
    public IPayments Invoice { get; set; }

    [ObjectDef]
    public virtual Checkout Checkout() => new Checkout(Invoice);
}
#endregion

[Component]
public class NeedsUnknownQualifier
{
    [Autowired, Qualifier("cash")]
    public IPayments Payments { get; set; }
}

public class HasDefault
{
    [Autowired(Required = false)]
    public IPayments Payments { get; set; } = new CardPayments();
}

public class NeedsEnumerable(IEnumerable<IPayments> all)
{
    public IEnumerable<IPayments> All => all;
}

public class NeedsFactory(Func<IPayments> create)
{
    public Func<IPayments> Create => create;
}

public class AutowiringTests
{
    [Test]
    public void Qualifier()
    {
        using var context = Start(typeof(CardPayments), typeof(InvoicePayments), typeof(Checkout));

        Assert.That(context.GetObject<Checkout>().Payments, Is.InstanceOf<InvoicePayments>());
    }

    [TestCase(typeof(QualifiedPaymentConfiguration))]
    [TestCase(typeof(LowerCasePaymentConfiguration))] // by name
    public void QualifierWorksWithConfigurationClasses(Type configuration)
    {
        using var context = Start(configuration, typeof(Checkout));

        Assert.That(context.GetObject<Checkout>().Payments, Is.InstanceOf<InvoicePayments>());
    }

    [Test]
    public void QualifierComparesNamesWithUpperAndLowerCase()
    {
        Assert.That(() => Start(typeof(PaymentConfiguration), typeof(Checkout)),
            Throws.TypeOf<UnsatisfiedDependencyException>().With.Message.Contains("expected at least 1 matching object"));
    }

    [Test]
    public void QualifierAndNameBothFit()
    {
        Assert.That(() => Start(typeof(QualifierAndNameConfiguration), typeof(Checkout)),
            Throws.TypeOf<UnsatisfiedDependencyException>().With.Message.Contains("expected single matching object but found 2"));
    }

    [Test]
    public void NameOfTheProperty()
    {
        using var context = Start(typeof(CheckoutConfiguration));

        Assert.That(context.GetObject<Checkout>().Payments, Is.InstanceOf<InvoicePayments>());
    }

    [Test]
    public void AllOfAType()
    {
        using var context = Start(typeof(CardPayments), typeof(InvoicePayments), typeof(PaymentOverview));

        var overview = context.GetObject<PaymentOverview>();
        Assert.That(overview.All, Has.Count.EqualTo(2));
        Assert.That(overview.Array, Has.Length.EqualTo(2));
        Assert.That(overview.ByName.Keys, Is.EquivalentTo(new[] { "Shop.Autowiring.CardPayments", "Shop.Autowiring.InvoicePayments" }));
        Assert.That(overview.Orders, Is.Null);
        Assert.That(overview.HasContext, Is.True);
    }

    [Test]
    public void ConstructorNeedsTheAttribute()
    {
        Assert.That(() => Start(typeof(CardPayments), typeof(WithoutAttribute)),
            Throws.TypeOf<ObjectCreationException>().With.Message.Contains("does not have a no-argument constructor"));
    }

    [Test]
    public void NothingFits()
    {
        Assert.That(() => Start(typeof(NeedsPayments)),
            Throws.TypeOf<ObjectCreationException>().With.InnerException.Message.Contains("Could not autowire property")
                .And.InnerException.InnerException.TypeOf<NullReferenceException>());
    }

    [Test]
    public void NoneHasTheQualifier()
    {
        Assert.That(() => Start(typeof(CardPayments), typeof(InvoicePayments), typeof(NeedsUnknownQualifier)),
            Throws.TypeOf<ObjectCreationException>().With.InnerException.InnerException.TypeOf<NullReferenceException>());
    }

    [Test]
    public void OptionalKeepsItsValue()
    {
        using var context = new XmlApplicationContext("file://~/Container/autowiring-properties.xml");

        Assert.That(context.GetObject<HasDefault>("byType").Payments, Is.InstanceOf<CardPayments>());
        Assert.That(context.GetObject<HasDefault>("attribute").Payments, Is.InstanceOf<CardPayments>());
    }

    [Test]
    public void ByTypeIgnoresPrimary()
    {
        using var context = new XmlApplicationContext("file://~/Container/autowiring.xml");

        Assert.That(() => context.ObjectFactory.Autowire(typeof(NeedsPayments), Spring.Objects.Factory.Config.AutoWiringMode.ByType, false),
            Throws.TypeOf<UnsatisfiedDependencyException>().With.Message.Contains("There are 2 objects of Type"));
    }

    [Test]
    public void SeveralFit()
    {
        Assert.That(() => Start(typeof(CardPayments), typeof(InvoicePayments), typeof(NeedsPayments)),
            Throws.TypeOf<ObjectCreationException>().With.InnerException.InnerException.Message.Contains("expected single matching object but found 2"));
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Container/autowiring.xml");

        Assert.That(context.GetObject<Checkout>("checkout").Payments, Is.InstanceOf<InvoicePayments>());
    }

    [TestCase(typeof(NeedsEnumerable))]
    [TestCase(typeof(NeedsFactory))]
    public void TypesThatAreNotCollected(Type type)
    {
        using var context = new XmlApplicationContext("file://~/Container/autowiring.xml");

        Assert.That(() => context.ObjectFactory.Autowire(type, Spring.Objects.Factory.Config.AutoWiringMode.Constructor, false),
            Throws.TypeOf<UnsatisfiedDependencyException>());
    }

    private static CodeConfigApplicationContext Start(params Type[] types)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(types.Contains);
        context.Refresh();
        return context;
    }
}
