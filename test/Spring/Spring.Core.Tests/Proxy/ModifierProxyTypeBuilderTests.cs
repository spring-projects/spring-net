using System.Reflection;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Proxy;

/// <summary>
/// Proxies override and implement methods with modifiers in their signature, such as those of 'in' and 'init'.
/// </summary>
[TestFixture]
public class ModifierProxyTypeBuilderTests
{
    public interface IPay
    {
        int Pay(in int amount);
        string Id { get; init; }
    }

    public class Payment : IPay
    {
        public virtual int Pay(in int amount) => amount;
        public virtual string Id { get; init; }
    }

    public interface IRepository<T>
    {
        int Save(in T item);
        int Count<TItem>(in TItem item);
    }

    public class Repository<T> : IRepository<T>
    {
        public virtual int Save(in T item) => 1;
        public virtual int Count<TItem>(in TItem item) => 2;
    }

    [Test]
    public void CompositionProxyOfAGenericTypeWithAnInParameter([Values] bool explicitImplementation)
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(Repository<int>), ExplicitInterfaceImplementation = explicitImplementation };

        IRepository<int> repository = (IRepository<int>) Activator.CreateInstance(builder.BuildProxyType());

#if NETFRAMEWORK
        Assert.That(() => repository.Save(3), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Save").And.Message.Contains(".NET Framework"));
        Assert.That(() => repository.Count("a"), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Count").And.Message.Contains(".NET Framework"));
#else
        Assert.That(repository.Save(3), Is.EqualTo(1));
        Assert.That(repository.Count("a"), Is.EqualTo(2));
#endif
    }

    [Test]
    public void AGenericTypeWithAnInParameterIsOverridden([Values] bool configurationClass)
    {
        Type type = configurationClass
            ? new ConfigurationClassEnhancer(new DefaultListableObjectFactory()).Enhance(typeof(Repository<int>))
            : new InheritanceProxyTypeBuilder { TargetType = typeof(Repository<int>) }.BuildProxyType();
        Repository<int> repository = (Repository<int>) Activator.CreateInstance(type);

        Assert.That(type.GetMethod("Save")!.DeclaringType, Is.EqualTo(type));
        Assert.That(type.GetMethod("Count")!.DeclaringType, Is.EqualTo(type));
        Assert.That(repository.Save(3), Is.EqualTo(1));
        Assert.That(repository.Count("a"), Is.EqualTo(2));
        Assert.That(repository.Count(3), Is.EqualTo(2));
    }

    [Test]
    public void CompositionProxy([Values] bool explicitImplementation)
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(Payment), ExplicitInterfaceImplementation = explicitImplementation };

        IPay pay = (IPay) Activator.CreateInstance(builder.BuildProxyType());
        typeof(IPay).GetProperty(nameof(IPay.Id))!.SetValue(pay, "a");

        Assert.That(pay.Pay(3), Is.EqualTo(3));
        Assert.That(pay.Id, Is.EqualTo("a"));
    }

    [Test]
    public void InheritanceProxyOverrides()
    {
        InheritanceProxyTypeBuilder builder = new() { TargetType = typeof(Payment) };

        AssertOverrides(builder.BuildProxyType());
    }

    [Test]
    public void ConfigurationClassOverrides()
    {
        AssertOverrides(new ConfigurationClassEnhancer(new DefaultListableObjectFactory()).Enhance(typeof(Payment)));
    }

    private static void AssertOverrides(Type proxyType)
    {
        foreach (string name in new[] { "Pay", "set_Id" })
        {
            MethodInfo method = proxyType.GetMethod(name)!;

            Assert.That(method.DeclaringType, Is.EqualTo(proxyType), name);
            Assert.That(method.GetBaseDefinition().DeclaringType, Is.EqualTo(typeof(Payment)), name);
        }
    }
}
