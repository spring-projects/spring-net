using NUnit.Framework;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Methods that return a type parameter, of the method or of the class, for value and reference types.
/// </summary>
[TestFixture]
public class GenericReturnProxyTests
{
    public enum ProxyKind
    {
        Composition,
        Decorator,
        DecoratorOfFinalMethods,
        Inheritance,
        InheritanceOfFinalMethods,
        Introduction
    }

    public enum Returned
    {
        Guid,
        StructWithAReference,
        Int,
        String
    }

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

    public class FinalEchoes : IEcho
    {
        public T Echo<T>(T value) => value;
        public T Self<T>() => (T) (object) this;
    }

    public class EchoesMixin : Echoes, AopAlliance.Aop.IAdvice;

    public interface IHolder<T>
    {
        T Hold(T value);
    }

    public class Holder<T> : IHolder<T>
    {
        public virtual T Hold(T value) => value;
    }

    public class FinalHolder<T> : IHolder<T>
    {
        public T Hold(T value) => value;
    }

    public class HolderMixin<T> : Holder<T>, AopAlliance.Aop.IAdvice;

    public record Product;

    public interface IFactory<TBase>
    {
        U Make<U>() where U : TBase, new();
    }

    // the constraints name the type parameter of the class, which the class below has a type for
    public class Factory<TBase> : IFactory<TBase>
    {
        public virtual U Make<U>() where U : TBase, new() => new U();
        public virtual U Same<U>() where U : IEquatable<TBase> => default;
    }

    public class ProductFactory : Factory<Product>;

    [Test]
    public void AConstraintOnTheTypeParameterOfABaseClass([Values] bool advised)
    {
        NopInterceptor advice = new();
        ProxyFactory factory = new(new ProductFactory());
        if (advised)
        {
            factory.AddAdvice(advice);
        }

        IFactory<Product> composed = (IFactory<Product>) factory.GetProxy();
        Type proxyType = new InheritanceAopProxyTypeBuilder(factory) { ProxyDeclaredMembersOnly = false }.BuildProxyType();
        IAopProxy inherited = (IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory]);
        ProductFactory derived = (ProductFactory) inherited.GetProxy();

        Assert.That(composed.Make<Product>(), Is.EqualTo(new Product()));
        Assert.That(derived.Make<Product>(), Is.EqualTo(new Product()));
        Assert.That(derived.Same<Product>(), Is.Null);
        Assert.That(advice.Count, Is.EqualTo(advised ? 3 : 0));
    }

    [Test]
    public void ATypeParameterOfTheMethod([Values] ProxyKind kind, [Values] Returned returned, [Values] bool advised)
    {
        NopInterceptor advice = advised ? new NopInterceptor() : null;
        object target = IsOfFinalMethods(kind) ? new FinalEchoes() : new Echoes();
        IEcho proxy = (IEcho) CreateProxy(kind, target, new EchoesMixin(), advice);

        switch (returned)
        {
            case Returned.Guid:
                AssertReturns(proxy.Echo, Guid.NewGuid());
                break;
            case Returned.StructWithAReference:
                AssertReturns(proxy.Echo, new Named("a", 1));
                break;
            case Returned.Int:
                AssertReturns(proxy.Echo, 3);
                break;
            default:
                AssertReturns(proxy.Echo, "b");
                break;
        }

        if (advised)
        {
            Assert.That(advice.Count, Is.EqualTo(1));
        }
    }

    [Test]
    public void ATargetThatReturnsItself([Values] ProxyKind kind, [Values] bool advised)
    {
        NopInterceptor advice = advised ? new NopInterceptor() : null;
        object target = IsOfFinalMethods(kind) ? new FinalEchoes() : new Echoes();
        IEcho proxy = (IEcho) CreateProxy(kind, target, new EchoesMixin(), advice);

        Assert.That(proxy.Self<IEcho>(), Is.SameAs(proxy));
        Assert.That(proxy.Self<object>(), Is.SameAs(proxy));
    }

    [Test]
    public void ATypeParameterOfTheClass([Values] ProxyKind kind, [Values] Returned returned, [Values] bool advised)
    {
        NopInterceptor advice = advised ? new NopInterceptor() : null;

        switch (returned)
        {
            case Returned.Guid:
                AssertHolds(kind, advice, Guid.NewGuid());
                break;
            case Returned.StructWithAReference:
                AssertHolds(kind, advice, new Named("a", 1));
                break;
            case Returned.Int:
                AssertHolds(kind, advice, 3);
                break;
            default:
                AssertHolds(kind, advice, "b");
                break;
        }
    }

    private static void AssertReturns<T>(Func<T, T> method, T value)
    {
        Assert.That(method(value), Is.EqualTo(value));
    }

    private static void AssertHolds<T>(ProxyKind kind, NopInterceptor advice, T value)
    {
        object target = IsOfFinalMethods(kind) ? new FinalHolder<T>() : new Holder<T>();
        IHolder<T> proxy = (IHolder<T>) CreateProxy(kind, target, new HolderMixin<T>(), advice);

        AssertReturns(proxy.Hold, value);
        if (advice != null)
        {
            Assert.That(advice.Count, Is.EqualTo(1));
        }
    }

    private static bool IsOfFinalMethods(ProxyKind kind)
    {
        return kind is ProxyKind.DecoratorOfFinalMethods or ProxyKind.InheritanceOfFinalMethods;
    }

    private static object CreateProxy(ProxyKind kind, object target, AopAlliance.Aop.IAdvice mixin, NopInterceptor advice)
    {
        ProxyFactory factory = kind == ProxyKind.Introduction
            ? new ProxyFactory { Target = new object() }
            : new ProxyFactory(target);
        factory.ProxyTargetType = kind is ProxyKind.Decorator or ProxyKind.DecoratorOfFinalMethods;

        if (kind == ProxyKind.Introduction)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor(mixin));
        }

        if (advice != null)
        {
            factory.AddAdvice(advice);
        }

        if (kind is ProxyKind.Inheritance or ProxyKind.InheritanceOfFinalMethods)
        {
            Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
            ExpressionEvaluator.GetValue(factory, "Activate()");
            IAopProxy aopProxy = (IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory]);
            return aopProxy.GetProxy();
        }

        return factory.GetProxy();
    }
}
