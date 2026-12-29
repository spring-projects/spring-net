using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Context.Support;
using Spring.Objects.Factory.Support;
using Spring.Proxy;

namespace Spring.Aop.Support;

/// <summary>
/// Pointcuts and the methods that implement an interface explicitly, whose names have the interface in front.
/// </summary>
[TestFixture]
public class ExplicitImplementationPointcutTests
{
    [Test]
    public void NamePointcutMatches([Values("Count", "Cou*", "*unt")] string mappedName, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var shelf = (IShelf) Proxy(new Shelf(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = mappedName }, proxyTargetType);

        Assert.That(shelf.Count(), Is.EqualTo(1));
        shelf.Add();

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void NamePointcutMatchesAGenericInterface([Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var store = (IStore<int>) Proxy(new Store(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        Assert.That(store.Count(), Is.EqualTo(1));

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void NamePointcutMatchesAnExplicitMethodBesideAPublicOne([Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(new Both(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        Assert.That(((IShelf) proxy).Count(), Is.EqualTo(1));
        Assert.That(advice.Calls, Is.EqualTo(1));

        if (proxyTargetType)
        {
            Assert.That(((Both) proxy).Count(), Is.EqualTo(10));
            Assert.That(advice.Calls, Is.EqualTo(2));
        }
    }

    [Test]
    public void NamePointcutStillMatchesTheFullName()
    {
        var pointcut = new NameMatchMethodPointcut();

        foreach (string mappedName in new[] { Explicit(typeof(Shelf), typeof(IShelf), "Count").Name, "*.IShelf.Count" })
        {
            pointcut.MappedName = mappedName;
            Assert.That(pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf)), Is.True, mappedName);
        }
    }

    [TestCase("Count", true)]
    [TestCase("Cou*", true)]
    [TestCase("Cou", false)]
    [TestCase("*.Count", false)]
    [TestCase("Both.Count", false)]
    public void NamePointcutMatchesAPublicMethodAsBefore(string mappedName, bool matches)
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = mappedName };

        Assert.That(pointcut.Matches(typeof(Both).GetMethod(nameof(Both.Count)), typeof(Both)), Is.EqualTo(matches));
    }

    [Test]
    public void OverriddenNameMatchingGetsTheNameInTheInterface()
    {
        var pointcut = new IgnoringCase { MappedName = "count" };

        Assert.That(pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf)), Is.True);
    }

    [TestCase(typeof(Shelf), @"^{0}\.Count$", TestName = "A pattern sees an explicit method as Class.Method")]
    [TestCase(typeof(Shelf), @"^{0}\..*\.Count$", TestName = "A pattern still sees the interface after the class")]
    [TestCase(typeof(Shelf), @"\.IShelf\.Count$", TestName = "A pattern still finds an explicit method by its interface")]
    [TestCase(typeof(Store), @"^{0}\.Count$", TestName = "A pattern sees a method of a generic interface as Class.Method")]
    public void RegularExpressionMatches(Type type, string pattern)
    {
        var pointcut = new SdkRegularExpressionMethodPointcut(pattern.Replace("{0}", Regex.Escape(type.ToString())));
        Type intf = type == typeof(Store) ? typeof(IStore<int>) : typeof(IShelf);

        Assert.That(pointcut.Matches(Explicit(type, intf, "Count"), type), Is.True);
    }

    [Test]
    public void RegularExpressionSeesAnOrdinaryMethodOnce()
    {
        var pointcut = new Candidates { Pattern = "nothing" };

        pointcut.Matches(typeof(Both).GetMethod(nameof(Both.Count)), typeof(Both));
        Assert.That(pointcut.Seen, Is.EqualTo(new[] { $"{typeof(Both)}.Count" }));

        pointcut.Seen.Clear();
        pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf));
        Assert.That(pointcut.Seen, Is.EqualTo(new[]
        {
            $"{typeof(Shelf)}.{Explicit(typeof(Shelf), typeof(IShelf), "Count").Name}",
            $"{typeof(Shelf)}.Count"
        }));
    }

    [Test]
    public void AutoProxyIsMadeForAnExplicitMethodThatARegularExpressionMatches()
    {
        var advice = new Recorder();
        object shelf = AutoProxied(typeof(Shelf),
            new RegularExpressionMethodPointcutAdvisor(advice) { Pattern = $@"^{Regex.Escape(typeof(Shelf).ToString())}\.Count$" });

        Assert.That(AopUtils.IsAopProxy(shelf), Is.True);
        ((IShelf) shelf).Count();
        ((IShelf) shelf).Add();
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AttributePointcutsMatch(
        [Values] AttributePointcut kind,
        [Values(typeof(MarkedOnMethod), typeof(MarkedOnInterface), typeof(MarkedGeneric))] Type type,
        [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(Activator.CreateInstance(type), Advisor(kind, advice), proxyTargetType);

        Save(proxy);

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AutoProxyIsMadeForAnExplicitMethodThatAlonePointcutMatches()
    {
        var advice = new Recorder();
        object shelf = AutoProxied(typeof(Shelf), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" });

        Assert.That(AopUtils.IsAopProxy(shelf), Is.True);
        ((IShelf) shelf).Count();
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AutoProxyIsMadeForAMarkedExplicitMethod(
        [Values] AttributePointcut kind,
        [Values(typeof(MarkedOnMethod), typeof(MarkedOnInterface), typeof(MarkedGeneric))] Type type)
    {
        var advice = new Recorder();
        object proxy = AutoProxied(type, Advisor(kind, advice));

        Assert.That(AopUtils.IsAopProxy(proxy), Is.True);
        Save(proxy);
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void CanApplyLooksAtTheExplicitMethodsOfTheProxiedInterfaces()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };

        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), null), Is.True);
        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), [typeof(IShelf)]), Is.True);
        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), [typeof(IDisposable)]), Is.False);
    }

    [Test]
    public void CanApplyLeavesOutAnInterfaceThatAProxyCannotImplement()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };

        Assert.That(AopUtils.CanApply(pointcut, typeof(Hidden), null), Is.False);
    }

    [TestCase(typeof(Ignored), "Count")]
    [TestCase(typeof(Serialized), "GetObjectData")]
    public void CanApplyLeavesOutAnInterfaceThatAProxySkips(Type type, string name)
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = name };

        Assert.That(AopUtils.CanApply(pointcut, type, null), Is.False);
        Assert.That(AopUtils.CanApply(pointcut, type, type.GetInterfaces()), Is.False, "with the interfaces named");
        object target = AutoProxied(type, new DefaultPointcutAdvisor(pointcut, new Recorder()));
        Assert.That(target, Is.TypeOf(type));
    }

    [Test]
    public void CanApplyTakesASkippedInterfaceThatAProxyImplementsAsABase()
    {
        var advice = new Recorder();
        object target = AutoProxied(typeof(OnIgnored),
            new DefaultPointcutAdvisor(new NameMatchMethodPointcut { MappedName = "Count" }, advice));

        Assert.That(((IIgnored) target).Count(), Is.EqualTo(1));
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [TestCase(false, TestName = "A matched explicit ref method throws from a composition proxy")]
    [TestCase(true, TestName = "A matched explicit ref method throws from a decorator proxy")]
    public void ExplicitRefMethodThrowsWhenItsNameMatches(bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(new RefHolder(),
            new DefaultPointcutAdvisor(new NameMatchMethodPointcut { MappedName = "At" }, advice), proxyTargetType);

        Assert.That(proxy is RefHolder, Is.EqualTo(proxyTargetType));
        Assert.That(() => { ((IRefHolder) proxy).At(); }, Throws.TypeOf<NotSupportedException>());
        Assert.That(advice.Calls, Is.Zero);
    }

    [Test]
    public void CanApplyLeavesOutTheExplicitMethodsOfAProxy()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };
        object proxy = Proxy(new Shelf(), new DefaultPointcutAdvisor(new Recorder()), false);

        Assert.That(AopUtils.CanApply(pointcut, proxy.GetType(), null), Is.False);
    }

    private static void Save(object proxy)
    {
        switch (proxy)
        {
            case IMarked<int> generic:
                generic.Save(1);
                break;
            case IMarked marked:
                marked.Save();
                marked.Other();
                break;
            default:
                ((IPlain) proxy).Save();
                break;
        }
    }

    private static IAdvisor Advisor(AttributePointcut kind, Recorder advice) => kind == AttributePointcut.AttributeMatchMethod
        ? new AttributeMatchMethodPointcutAdvisor
        {
            Advice = advice,
            Attribute = typeof(MarkedAttribute),
            CheckInterfaces = true
        }
        : new DefaultPointcutAdvisor(new AttributeMatchingPointcut(null, typeof(MarkedAttribute)), advice);

    private static object Proxy(object target, IAdvisor advisor, bool proxyTargetType)
    {
        var factory = new ProxyFactory(target) { ProxyTargetType = proxyTargetType };
        factory.AddAdvisor(advisor);
        return factory.GetProxy();
    }

    private static object AutoProxied(Type type, IAdvisor advisor)
    {
        var context = new GenericApplicationContext();
        context.ObjectFactory.RegisterObjectDefinition("creator", new RootObjectDefinition(typeof(DefaultAdvisorAutoProxyCreator)));
        context.ObjectFactory.RegisterSingleton("advisor", advisor);
        context.ObjectFactory.RegisterObjectDefinition("target", new RootObjectDefinition(type));
        context.Refresh();
        return context.GetObject("target");
    }

    private static System.Reflection.MethodInfo Explicit(Type type, Type intf, string name)
    {
        var map = type.GetInterfaceMap(intf);
        return map.TargetMethods[Array.FindIndex(map.InterfaceMethods, m => m.Name == name)];
    }

    public enum AttributePointcut
    {
        AttributeMatchMethod,
        AttributeMatching
    }

    public sealed class Recorder : IMethodInterceptor
    {
        public int Calls { get; private set; }

        public object Invoke(IMethodInvocation invocation)
        {
            Calls++;
            return invocation.Proceed();
        }
    }

    private sealed class Candidates : SdkRegularExpressionMethodPointcut
    {
        public List<string> Seen { get; } = [];

        protected override bool Matches(string pattern, int patternIndex)
        {
            Seen.Add(pattern);
            return base.Matches(pattern, patternIndex);
        }
    }

    private sealed class IgnoringCase : NameMatchMethodPointcut
    {
        protected override bool IsMatch(string methodName, string mappedName) =>
            string.Equals(methodName, mappedName, StringComparison.OrdinalIgnoreCase);
    }

    public interface IShelf
    {
        int Count();
        void Add();
    }

    public class Shelf : IShelf
    {
        int IShelf.Count() => 1;

        void IShelf.Add()
        {
        }
    }

    public class Both : IShelf
    {
        public virtual int Count() => 10;

        int IShelf.Count() => 1;

        void IShelf.Add()
        {
        }
    }

    public interface IStore<T>
    {
        T Count();
    }

    public class Store : IStore<int>
    {
        int IStore<int>.Count() => 1;
    }

    private interface IHidden
    {
        int Count();
    }

    public class Hidden : IHidden
    {
        int IHidden.Count() => 1;
    }

    [ProxyIgnore]
    public interface IIgnored
    {
        int Count();
    }

    public class Ignored : IIgnored
    {
        int IIgnored.Count() => 1;
    }

    public interface IOnIgnored : IIgnored;

    public class OnIgnored : IOnIgnored
    {
        int IIgnored.Count() => 1;
    }

    public class Serialized : ISerializable
    {
        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
        }
    }

    public interface IRefHolder
    {
        ref int At();
    }

    public class RefHolder : IRefHolder
    {
        private int _value;

        ref int IRefHolder.At() => ref _value;
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MarkedAttribute : Attribute;

    public interface IPlain
    {
        void Save();
    }

    public class MarkedOnMethod : IPlain
    {
        [Marked]
        void IPlain.Save()
        {
        }
    }

    public interface IMarked
    {
        [Marked] void Save();
        void Other();
    }

    public class MarkedOnInterface : IMarked
    {
        void IMarked.Save()
        {
        }

        void IMarked.Other()
        {
        }
    }

    public interface IMarked<T>
    {
        [Marked] void Save(T item);
    }

    public class MarkedGeneric : IMarked<int>
    {
        void IMarked<int>.Save(int item)
        {
        }
    }
}
