using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Parsing;
using Spring.Objects.Factory.Support;

namespace Shop.CodeConfiguration;

public interface IPaymentGateway;

public class TestGateway : IPaymentGateway;

public class LiveGateway : IPaymentGateway;

public class PaymentService(IPaymentGateway gateway)
{
    public IPaymentGateway Gateway => gateway;
}

public class RefundService(IPaymentGateway gateway)
{
    public IPaymentGateway Gateway => gateway;
}

public class Checkout(IPaymentGateway gateway)
{
    public IPaymentGateway Gateway => gateway;
}

#region code-configuration-class
[Configuration]
public class PaymentConfiguration
{
    [ObjectDef]
    public virtual IPaymentGateway Gateway()
        => new TestGateway();

    [ObjectDef]
    public virtual PaymentService Payments()
        => new PaymentService(Gateway());

    [ObjectDef]
    public virtual RefundService Refunds()
        => new RefundService(Gateway());
}
#endregion

#region code-configuration-import
[Configuration]
[Import(typeof(PaymentConfiguration))]
public class CheckoutConfiguration
{
    // An object of the other class.
    [Autowired]
    public IPaymentGateway Gateway { get; set; }

    [ObjectDef]
    public virtual Checkout Checkout() => new Checkout(Gateway);
}
#endregion

[Configuration]
public class NotVirtual
{
    [ObjectDef]
    public IPaymentGateway Gateway() => new TestGateway();
}

[Configuration]
public class WithParameter
{
    [ObjectDef]
    public virtual PaymentService Payments(IPaymentGateway gateway) => new(gateway);
}

[Configuration]
public class WithStaticMethod
{
    [ObjectDef]
    public static IPaymentGateway Gateway() => new TestGateway();
}

[Configuration]
public sealed class SealedConfiguration;

[Configuration]
internal class InternalConfiguration;

[Configuration]
public class WithProtectedMethod
{
    [ObjectDef]
    protected virtual IPaymentGateway Gateway() => new TestGateway();
}

[Configuration]
public class WithConstructor
{
    [Autowired]
    public WithConstructor(IPaymentGateway gateway)
    {
    }
}

[Configuration]
public class WithNull
{
    [ObjectDef]
    public virtual IPaymentGateway Gateway() => null;
}

[Configuration]
public class WithAsyncMethod
{
    [ObjectDef]
    public virtual async Task<IPaymentGateway> Gateway()
    {
        await Task.Yield();
        return new TestGateway();
    }
}

[Configuration]
public class LiveConfiguration
{
    [ObjectDef]
    public virtual IPaymentGateway Gateway() => new LiveGateway();
}

public class WithoutAttribute
{
    [ObjectDef]
    public virtual IPaymentGateway Gateway() => new TestGateway();
}

[Configuration]
[Import(typeof(WithoutAttribute))]
public class ImportsWithoutAttribute;

[Configuration]
public class WithOptions
{
    [ObjectDef(Names = "bank,cardGateway")]
    public virtual IPaymentGateway Gateway() => new TestGateway();

    [ObjectDef]
    [Scope(ObjectScope.Prototype)]
    public virtual IPaymentGateway Fresh() => new LiveGateway();

    [ObjectDef]
    [DependsOn("Second")]
    public virtual Recorded First() => new("first");

    [ObjectDef]
    public virtual Recorded Second() => new("second");
}

public class Recorded
{
    public Recorded(string name) => Console.WriteLine(name);
}

[Configuration]
public class WithLazyObject
{
    [ObjectDef]
    [Lazy]
    public virtual Recorded Report() => new("report");
}

public class CodeConfigurationTests
{
    [Test]
    public void BothServicesShareTheGateway()
    {
        using var context = Start(typeof(PaymentConfiguration));

        Assert.That(context.GetObject<PaymentService>().Gateway, Is.SameAs(context.GetObject<RefundService>().Gateway));
        Assert.That(context.GetObject<PaymentService>("Payments"), Is.Not.Null);
    }

    [Test]
    public void ImportedClass()
    {
        using var context = Start(typeof(CheckoutConfiguration));

        Assert.That(context.GetObject<Checkout>().Gateway, Is.SameAs(context.GetObject<PaymentService>().Gateway));
    }

    [TestCase(typeof(NotVirtual), "must be public virtual")]
    [TestCase(typeof(WithParameter), "must not accept parameters")]
    [TestCase(typeof(WithStaticMethod), "must not be static")]
    [TestCase(typeof(SealedConfiguration), "may not be sealed")]
    public void BrokenRuleStopsTheStart(Type configuration, string message)
    {
        Assert.That(() => Start(configuration), Throws.TypeOf<ObjectDefinitionParsingException>().With.Message.Contains(message));
    }

    [Test]
    public void ClassIsPublicWithoutConstructorParameters()
    {
        Assert.That(() => Start(typeof(InternalConfiguration)), Throws.TypeOf<TypeLoadException>());
        Assert.That(() => Start(typeof(WithConstructor), typeof(PaymentConfiguration)), Throws.TypeOf<ObjectCreationException>());
    }

    [Test]
    public void NullStopsTheStart()
    {
        Assert.That(() => Start(typeof(WithNull)), Throws.TypeOf<ObjectCreationException>());
    }

    [Test]
    public void ProtectedMethodIsIgnored()
    {
        using var context = Start(typeof(WithProtectedMethod));

        Assert.That(context.ContainsObject("Gateway"), Is.False);
    }

    [Test]
    public void AsyncMethodGivesTheTask()
    {
        using var context = Start(typeof(WithAsyncMethod));

        Assert.That(context.GetObject("Gateway"), Is.InstanceOf<Task<IPaymentGateway>>());
        Assert.That(() => context.GetObject<IPaymentGateway>(), Throws.TypeOf<NoSuchObjectDefinitionException>());
    }

    [Test]
    public void OneOfTwoMethodsWithTheSameNameIsLost()
    {
        using var context = Start(typeof(PaymentConfiguration), typeof(LiveConfiguration));

        Assert.That(context.GetObjects<IPaymentGateway>(), Has.Count.EqualTo(1));
    }

    [Test]
    public void ImportNeedsTheAttribute()
    {
        using var context = Start(typeof(ImportsWithoutAttribute));

        Assert.That(context.GetObject("Gateway"), Is.InstanceOf<IObjectDefinition>());
    }

    [Test]
    public void Options()
    {
        var output = Tests.ConsoleOutput.Of(() =>
        {
            using var context = Start(typeof(WithOptions));

            Assert.That(context.GetObject("bank"), Is.SameAs(context.GetObject("Gateway")));
            Assert.That(context.GetObject("cardGateway"), Is.SameAs(context.GetObject("Gateway")));
            var fresh = context.GetObject("Fresh");
            Assert.That(context.GetObject("Fresh"), Is.Not.SameAs(fresh));
        });

        Assert.That(output, Is.EqualTo(new[] { "second", "first" }));
    }

    [Test]
    public void LazyObject()
    {
        var output = Tests.ConsoleOutput.Of(() =>
        {
            using var context = Start(typeof(WithLazyObject));
            Console.WriteLine("started");
            context.GetObject("Report");
        });

        Assert.That(output, Is.EqualTo(new[] { "started", "report" }));
    }

    [Test]
    public void OnlyTheReturnTypeIsKnownBefore()
    {
        using var context = Start(typeof(WithOptions));

        Assert.That(() => context.GetObject<LiveGateway>(), Throws.TypeOf<NoSuchObjectDefinitionException>());
    }

    private static CodeConfigApplicationContext Start(params Type[] configurations)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(configurations.Contains);
        context.Refresh();
        return context;
    }
}
