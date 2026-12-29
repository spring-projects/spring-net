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
