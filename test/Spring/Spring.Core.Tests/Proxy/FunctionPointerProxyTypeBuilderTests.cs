using NUnit.Framework;

namespace Spring.Proxy;

/// <summary>
/// Reflection.Emit can't write a function pointer into a signature, so a proxy can't override or implement a method
/// with one.
/// </summary>
[TestFixture]
public unsafe class FunctionPointerProxyTypeBuilderTests
{
    public interface ICalling
    {
        int Call(delegate*<int> function);
    }

    public class Calling : ICalling
    {
        public virtual int Call(delegate*<int> function) => function();
    }

    public class ExplicitCalling : ICalling
    {
        int ICalling.Call(delegate*<int> function) => function();
    }

    [Test]
    public void ACompositionProxyCannotImplementTheMethod()
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(Calling) };

        Assert.That(() => builder.BuildProxyType(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Call").And.Message.Contains("function pointer"));
    }

    [Test]
    public void AnInheritanceProxyLeavesTheMethodToTheClass([Values(typeof(Calling), typeof(ExplicitCalling))] Type targetType)
    {
        InheritanceProxyTypeBuilder builder = new() { TargetType = targetType };

        ICalling proxy = (ICalling) Activator.CreateInstance(builder.BuildProxyType());

        Assert.That(proxy.Call(&Five), Is.EqualTo(5));
    }

    public interface INamed
    {
        string Name();
    }

    public class OnlyConstructed : INamed
    {
        public OnlyConstructed(delegate*<int> function)
        {
        }

        public string Name() => "constructed";
    }

    public class Named<T> : INamed
    {
        public string Name() => "named";
    }

    public class Constructed
    {
        public Constructed()
        {
        }

        public Constructed(delegate*<int> function)
        {
        }
    }

    [Test]
    public void AnInheritanceProxyLeavesOutAConstructorWithAFunctionPointer()
    {
        InheritanceProxyTypeBuilder builder = new() { TargetType = typeof(Constructed) };

        Assert.That(Activator.CreateInstance(builder.BuildProxyType()), Is.InstanceOf<Constructed>());
    }

    [Test]
    public void ACompositionProxyNeedsAConstructorWithoutAFunctionPointer()
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(OnlyConstructed) };

        Assert.That(() => builder.BuildProxyType(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("constructor").And.Message.Contains("function pointer"));
    }

    [Test]
    public void ACompositionProxyCannotHoldAGenericTypeOfFunctionPointers()
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = typeof(Named<delegate*<void>[]>) };

        Assert.That(() => builder.BuildProxyType(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("function pointer").And.Message.Contains("Derive a class"));
    }

    private static int Five() => 5;
}
