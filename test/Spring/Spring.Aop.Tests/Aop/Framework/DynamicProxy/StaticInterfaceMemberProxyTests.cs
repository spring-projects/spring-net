#if NET
using NUnit.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Classes whose interfaces have members that a proxy can't implement: static or internal ones. A proxy that derives
/// from the class inherits them. A proxy of interfaces leaves out an interface where such a member is abstract, and
/// those that derive from it.
/// </summary>
[TestFixture]
public class StaticInterfaceMemberProxyTests
{
    public interface IShown
    {
        string Show();
    }

    public interface IKinded
    {
        static abstract string Kind { get; }
        static abstract event EventHandler Changed;
        string Name();
    }

    public interface IDerivedKinded : IKinded
    {
        string Extra();
    }

    // gives the members of its base interface a body; a proxy of interfaces leaves it out all the same
    public interface IDefaultedKinded : IKinded
    {
        static string IKinded.Kind => "defaulted";

        static event EventHandler IKinded.Changed
        {
            add { }
            remove { }
        }
    }

    public interface IVirtualKind
    {
        static virtual string Kind => "virtual";
        string Name();
    }

    // makes a member abstract that its base interface gave a body
    public interface IReopenedKind : IVirtualKind
    {
        static abstract string IVirtualKind.Kind { get; }
    }

    public interface ILeftKind : IVirtualKind
    {
        static string IVirtualKind.Kind => "left";
    }

    public interface IRightKind : IVirtualKind
    {
        static string IVirtualKind.Kind => "right";
    }

    public class Parsed : IParsable<Parsed>, IShown
    {
        public static Parsed Parse(string s, IFormatProvider provider) => new();

        public static bool TryParse(string s, IFormatProvider provider, out Parsed result)
        {
            result = new();
            return true;
        }

        public string Show() => "shown";
    }

    public class OnlyParsed : IParsable<OnlyParsed>
    {
        public static OnlyParsed Parse(string s, IFormatProvider provider) => new();

        public static bool TryParse(string s, IFormatProvider provider, out OnlyParsed result)
        {
            result = new();
            return true;
        }

        public virtual string Show() => "shown";
    }

    public class Kinded : IKinded, IShown
    {
        public static string Kind => "kinded";

        public static event EventHandler Changed
        {
            add { }
            remove { }
        }

        public string Name() => "name";
        public string Show() => "shown";
    }

    public class DerivedKinded : IDerivedKinded, IShown
    {
        static string IKinded.Kind => "derived";

        static event EventHandler IKinded.Changed
        {
            add { }
            remove { }
        }

        public string Name() => "name";
        public string Extra() => "extra";
        public string Show() => "shown";
    }

    public class DefaultedKinded : IDefaultedKinded, IShown
    {
        public string Name() => "name";
        public string Show() => "shown";
    }

    public class ReopenedKinded : IReopenedKind
    {
        static string IVirtualKind.Kind => "own";
        public string Name() => "name";
    }

    public class VirtualKinded : IVirtualKind
    {
        public static string Kind => "own";
        public string Name() => "name";
    }

    public class TwiceKinded : ILeftKind, IRightKind
    {
        public static string Kind => "own";
        public string Name() => "name";
    }

    public class ExplicitKinded : IKinded, IShown
    {
        static string IKinded.Kind => "explicit";

        static event EventHandler IKinded.Changed
        {
            add { }
            remove { }
        }

        string IKinded.Name() => "name";
        public string Show() => "shown";
    }

    public class OnlyExplicitKinded : IKinded
    {
        static string IKinded.Kind => "explicit";

        static event EventHandler IKinded.Changed
        {
            add { }
            remove { }
        }

        string IKinded.Name() => "name";
    }

    public class KindedMixin : IKinded, AopAlliance.Aop.IAdvice
    {
        static string IKinded.Kind => "mixin";

        static event EventHandler IKinded.Changed
        {
            add { }
            remove { }
        }

        public string Name() => "mixin";
    }

    public interface IHidden
    {
        string Name();
        internal string Secret();
    }

    public interface IWithDefault
    {
        string Name();
        internal string Secret() => "default";
    }

    public class Hiding : IHidden, IShown
    {
        public string Name() => "name";
        string IHidden.Secret() => "secret";
        public string Show() => "shown";
    }

    public class Defaulting : IWithDefault
    {
        public string Name() => "name";
    }

    public class OwnDefaulting : IWithDefault
    {
        public string Name() => "name";
        public string Secret() => "own";
    }

    public class ExplicitDefaulting : IWithDefault
    {
        public string Name() => "name";
        string IWithDefault.Secret() => "own";
    }

    public enum ProxyKind
    {
        Composition,
        Decorator,
        Inheritance,
        AutoProxy
    }

    [Test]
    public void AClassWithAnotherInterfaceIsProxied([Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new Parsed(), interceptor);

        Assert.That(((IShown) proxy).Show(), Is.EqualTo("shown"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
        // a proxy of interfaces can't give the static members; one that derives from the class has them
        Assert.That(proxy is IParsable<Parsed>, Is.EqualTo(Derives(kind)));
    }

    [Test]
    public void AClassWithOnlySuchAnInterfaceGetsAProxyThatDerivesFromIt([Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new OnlyParsed(), interceptor);

        // such an interface can't be a type argument
        Assert.That(proxy, Is.InstanceOf<OnlyParsed>().And.InstanceOf(typeof(IParsable<OnlyParsed>)));
        Assert.That(((OnlyParsed) proxy).Show(), Is.EqualTo("shown"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void TheInstanceMembersRunThroughTheInterfaceWhereTheProxyHasIt(
        [Values(typeof(Kinded), typeof(DerivedKinded), typeof(DefaultedKinded))] Type targetType, [Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, Activator.CreateInstance(targetType), interceptor);

        Assert.That(((IShown) proxy).Show(), Is.EqualTo("shown"));
        Assert.That(proxy is IKinded, Is.EqualTo(Derives(kind)));
        if (proxy is IKinded kinded)
        {
            Assert.That(kinded.Name(), Is.EqualTo("name"));
            Assert.That(interceptor.Count, Is.EqualTo(2));
        }

        if (proxy is IDerivedKinded derived)
        {
            Assert.That(derived.Extra(), Is.EqualTo("extra"));
        }
    }

    [Test]
    public void AnInterfaceWithStaticVirtualMembersIsImplemented(
        [Values(typeof(VirtualKinded), typeof(TwiceKinded), typeof(ReopenedKinded))] Type targetType, [Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, Activator.CreateInstance(targetType), interceptor);

        Assert.That(proxy, Is.InstanceOf<IVirtualKind>());
        Assert.That(((IVirtualKind) proxy).Name(), Is.EqualTo("name"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void AnInterfaceWithAnAbstractInternalMemberIsForAProxyThatDerivesFromTheClass([Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new Hiding(), interceptor);

        Assert.That(((IShown) proxy).Show(), Is.EqualTo("shown"));
        Assert.That(proxy is IHidden, Is.EqualTo(Derives(kind)));
        if (proxy is IHidden hidden)
        {
            Assert.That(hidden.Name(), Is.EqualTo("name"));
            Assert.That(interceptor.Count, Is.EqualTo(2));
        }
    }

    // a proxy of interfaces can implement an internal member that has a body, and forwards it like any other
    [TestCase(ProxyKind.Composition, typeof(Defaulting), "default")]
    [TestCase(ProxyKind.Composition, typeof(OwnDefaulting), "own")]
    [TestCase(ProxyKind.AutoProxy, typeof(Defaulting), "default")]
    [TestCase(ProxyKind.AutoProxy, typeof(OwnDefaulting), "own")]
    public void AProxyOfInterfacesForwardsAnInternalMemberThatHasABody(ProxyKind kind, Type targetType, string secret)
    {
        NopInterceptor interceptor = new();

        IWithDefault proxy = (IWithDefault) CreateProxy(kind, Activator.CreateInstance(targetType), interceptor);

        Assert.That(proxy.Name(), Is.EqualTo("name"));
        Assert.That(proxy.Secret(), Is.EqualTo(secret));
        Assert.That(interceptor.Count, Is.EqualTo(2));
    }

    // a proxy that derives from the class can't reach the member, which stays as the class has it, without advice
    [Test]
    public void AProxyThatDerivesFromTheClassLeavesItAnInternalMember(
        [Values(ProxyKind.Decorator, ProxyKind.Inheritance)] ProxyKind kind,
        [Values(typeof(Defaulting), typeof(OwnDefaulting), typeof(ExplicitDefaulting))] Type targetType)
    {
        NopInterceptor interceptor = new();

        IWithDefault proxy = (IWithDefault) CreateProxy(kind, Activator.CreateInstance(targetType), interceptor);

        Assert.That(proxy.Name(), Is.EqualTo("name"));
        Assert.That(proxy.Secret(), Is.EqualTo(targetType == typeof(Defaulting) ? "default" : "own"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void ANamedInterfaceWithAnInternalMemberIsAnError()
    {
        ProxyFactory factory = new(new Hiding());
        factory.AddInterface(typeof(IHidden));

        Assert.That(() => factory.GetProxy(), Throws.TypeOf<AopConfigException>().With.Message.Contains("internal"));
    }

    [Test]
    public void AnInterfaceWithoutABodyThatIsIntroducedIsAnError()
    {
        ProxyFactory factory = new(new Parsed());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new KindedMixin(), typeof(IKinded)));

        Assert.That(() => factory.GetProxy(), Throws.TypeOf<AopConfigException>().With.Message.Contains("static"));
    }

    [Test]
    public void AutoProxyingLeavesAClassAloneThatOnlyMatchesWhereNoProxyCanReach()
    {
        NopInterceptor interceptor = new();

        object both = AutoProxy(new ExplicitKinded(), new NameMatchMethodPointcutAdvisor(interceptor) { MappedName = "Name" });
        object only = AutoProxy(new OnlyExplicitKinded(), new NameMatchMethodPointcutAdvisor(interceptor) { MappedName = "Name" });

        Assert.That(AopUtils.IsAopProxy(both), Is.False);
        Assert.That(((IKinded) only).Name(), Is.EqualTo("name"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void ANamedInterfaceThatTheProxyCannotImplementIsAnError([Values] bool proxyTargetType)
    {
        ProxyFactory factory = new(proxyTargetType ? new Parsed() : new Kinded()) { ProxyTargetType = proxyTargetType };
        factory.AddInterface(typeof(IParsable<Parsed>));

        if (proxyTargetType)
        {
            Assert.That(factory.GetProxy(), Is.InstanceOf(typeof(IParsable<Parsed>)));
        }
        else
        {
            factory.AddInterface(typeof(IKinded));
            Assert.That(() => factory.GetProxy(), Throws.TypeOf<AopConfigException>().With.Message.Contains("static"));
        }
    }

    [Test]
    public void AnInterfaceThatTheClassDoesNotImplementIsAnErrorToo([Values] bool proxyTargetType)
    {
        ProxyFactory factory = new(new Kinded()) { ProxyTargetType = proxyTargetType };
        factory.AddInterface(typeof(IParsable<Parsed>));

        Assert.That(() => factory.GetProxy(), Throws.TypeOf<AopConfigException>().With.Message.Contains("IParsable"));
    }

    [Test]
    public void ProxyInterfacesOfAFactoryObjectThatCannotBeImplementedIsAnError([Values] bool singleton)
    {
        ProxyFactoryObject factory = new()
        {
            Target = new Parsed(),
            IsSingleton = singleton,
            ProxyInterfaces = [typeof(IParsable<Parsed>).AssemblyQualifiedName]
        };

        Assert.That(() => factory.GetObject(), Throws.TypeOf<AopConfigException>().With.Message.Contains("IParsable"));
    }

    [Test]
    public void AFactoryObjectThatNamesNoInterfaceProxiesTheClass([Values] bool singleton)
    {
        NopInterceptor interceptor = new();
        ProxyFactoryObject factory = new() { Target = new Parsed(), IsSingleton = singleton };
        factory.AddAdvice(interceptor);

        IShown shown = (IShown) factory.GetObject();

        Assert.That(shown.Show(), Is.EqualTo("shown"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    private static bool Derives(ProxyKind kind) => kind is ProxyKind.Decorator or ProxyKind.Inheritance;

    private static object CreateProxy(ProxyKind kind, object target, NopInterceptor interceptor)
    {
        if (kind == ProxyKind.AutoProxy)
        {
            return AutoProxy(target, new DefaultPointcutAdvisor(TruePointcut.True, interceptor));
        }

        ProxyFactory factory = new(target) { ProxyTargetType = kind == ProxyKind.Decorator };
        factory.AddAdvice(interceptor);
        if (kind != ProxyKind.Inheritance)
        {
            return factory.GetProxy();
        }

        Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
        ExpressionEvaluator.GetValue(factory, "Activate()");
        return ((IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory])).GetProxy();
    }

    private static object AutoProxy(object target, IAdvisor advisor)
    {
        DefaultListableObjectFactory factory = new();
        factory.RegisterSingleton("advisor", advisor);
        factory.AddObjectPostProcessor(new DefaultAdvisorAutoProxyCreator { ObjectFactory = factory });
        factory.RegisterObjectDefinition("target", new RootObjectDefinition(target.GetType()));
        return factory.GetObject("target");
    }
}
#endif
