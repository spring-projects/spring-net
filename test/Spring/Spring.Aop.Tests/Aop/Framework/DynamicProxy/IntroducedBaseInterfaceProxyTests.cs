using AopAlliance.Aop;
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Aop.Target;
using Spring.Expressions;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// An introduction of an interface covers the interfaces that it derives from, unless they are the target's.
/// </summary>
[TestFixture]
public class IntroducedBaseInterfaceProxyTests
{
    public interface IStored
    {
        string Store();
    }

    public interface ITracked : IStored
    {
        string Track();
    }

    public interface IAudited : IStored
    {
        string Audit();
    }

    public class Tracking : ITracked, IAdvice
    {
        public string Store() => "tracked";
        public string Track() => "track";
    }

    public class Auditing : IAudited, IAdvice
    {
        public string Store() => "audited";
        public string Audit() => "audit";
    }

    public class Plain;

    public class Shop : IStored
    {
        public string Store() => "shop";
    }

    public interface IShelf : IStored;

    public class PlainShelf : Plain, IShelf
    {
        public string Store() => "shelf";
    }

    public enum ProxyKind
    {
        Composition,
        Decorator,
        Inheritance,
        AutoProxy
    }

    [Test]
    public void TheIntroductionAnswersForABaseInterfaceThatTheTargetLacks([Values] ProxyKind kind, [Values] bool advised)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new Plain(), advised ? interceptor : null);

        Assert.That(((ITracked) proxy).Track(), Is.EqualTo("track"));
        Assert.That(((IStored) proxy).Store(), Is.EqualTo("tracked"));
        Assert.That(interceptor.Count, Is.EqualTo(advised ? 2 : 0));
    }

    [Test]
    public void TheTargetKeepsABaseInterfaceThatItImplements([Values] ProxyKind kind, [Values] bool advised)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new Shop(), advised ? interceptor : null);

        Assert.That(((ITracked) proxy).Track(), Is.EqualTo("track"));
        Assert.That(((IStored) proxy).Store(), Is.EqualTo("shop"));
        Assert.That(interceptor.Count, Is.EqualTo(advised ? 2 : 0));
    }

    [Test]
    public void TheIntroductionThatWasAddedLastAnswersForASharedBaseInterface()
    {
        ProxyFactory factory = new(new Plain());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Tracking(), typeof(ITracked)));
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Auditing(), typeof(IAudited)));

        object proxy = factory.GetProxy();

        Assert.That(((ITracked) proxy).Track(), Is.EqualTo("track"));
        Assert.That(((IAudited) proxy).Audit(), Is.EqualTo("audit"));
        Assert.That(((IStored) proxy).Store(), Is.EqualTo("audited"));
    }

    // the target source says less about the target than the caller, who named an interface of it
    [Test]
    public void TheTargetKeepsAnInterfaceThatWasNamedForIt(
        [Values(typeof(IStored), typeof(IShelf))] Type named, [Values] bool proxyTargetType, [Values] bool advised)
    {
        ProxyFactory factory = new(named, new SingletonTargetSource(new PlainShelf(), typeof(Plain))) { ProxyTargetType = proxyTargetType };
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Tracking(), typeof(ITracked)));
        if (advised)
        {
            factory.AddAdvice(new NopInterceptor());
        }

        object proxy = factory.GetProxy();

        Assert.That(((IStored) proxy).Store(), Is.EqualTo("shelf"));
        Assert.That(((ITracked) proxy).Track(), Is.EqualTo("track"));
    }

    // only the derived interface is introduced
    private static object CreateProxy(ProxyKind kind, object target, NopInterceptor interceptor)
    {
        DefaultIntroductionAdvisor introduction = new(new Tracking(), typeof(ITracked));
        if (kind == ProxyKind.AutoProxy)
        {
            DefaultListableObjectFactory objects = new();
            objects.RegisterSingleton("introduction", introduction);
            if (interceptor != null)
            {
                objects.RegisterSingleton("advisor", new DefaultPointcutAdvisor(TruePointcut.True, interceptor));
            }

            objects.AddObjectPostProcessor(new DefaultAdvisorAutoProxyCreator { ObjectFactory = objects });
            objects.RegisterObjectDefinition("target", new RootObjectDefinition(target.GetType()));
            return objects.GetObject("target");
        }

        ProxyFactory factory = new(target) { ProxyTargetType = kind == ProxyKind.Decorator };
        factory.AddIntroduction(introduction);
        if (interceptor != null)
        {
            factory.AddAdvice(interceptor);
        }

        if (kind != ProxyKind.Inheritance)
        {
            return factory.GetProxy();
        }

        Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
        ExpressionEvaluator.GetValue(factory, "Activate()");
        return ((IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory])).GetProxy();
    }
}
