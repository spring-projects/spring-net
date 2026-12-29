using NUnit.Framework;

namespace Spring.Proxy;

/// <summary>
/// Methods that return a type parameter, for value and reference types.
/// </summary>
[TestFixture]
public class GenericReturnProxyTypeBuilderTests
{
    public record struct Named(string Name, int Number);

    public interface IEcho
    {
        T Echo<T>(T value);
        T Self<T>();
    }

    public class Echoes : IEcho
    {
        public virtual T Echo<T>(T value) => value;
        public virtual T Self<T>() => (T) (object) this;
    }

    [Test]
    public void CompositionProxy([Values] bool explicitImplementation)
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(Echoes), ExplicitInterfaceImplementation = explicitImplementation };
        IEcho proxy = (IEcho) Activator.CreateInstance(builder.BuildProxyType());

        AssertEchoes(proxy);
        Assert.That(proxy.Self<IEcho>(), Is.SameAs(proxy));
        Assert.That(proxy.Self<object>(), Is.SameAs(proxy));
    }

    [Test]
    public void InheritanceProxy()
    {
        InheritanceProxyTypeBuilder builder = new() { TargetType = typeof(Echoes) };
        IEcho proxy = (IEcho) Activator.CreateInstance(builder.BuildProxyType());

        AssertEchoes(proxy);
        Assert.That(proxy.Self<IEcho>(), Is.SameAs(proxy));
    }

    private static void AssertEchoes(IEcho proxy)
    {
        Guid id = Guid.NewGuid();

        Assert.That(proxy.Echo(id), Is.EqualTo(id));
        Assert.That(proxy.Echo(new Named("a", 1)), Is.EqualTo(new Named("a", 1)));
        Assert.That(proxy.Echo(3), Is.EqualTo(3));
        Assert.That(proxy.Echo("b"), Is.EqualTo("b"));
    }
}
