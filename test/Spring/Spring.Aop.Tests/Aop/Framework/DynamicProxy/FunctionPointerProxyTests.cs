using AopAlliance.Aop;
using NUnit.Framework;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Reflection.Emit can't write a function pointer into a signature, so a proxy can't override or implement a method
/// with one. A proxy that derives from the class leaves it to the class, unless an advice applies to it: then there is
/// no proxy, as for a proxy of its interface.
/// </summary>
[TestFixture]
public unsafe class FunctionPointerProxyTests
{
    public interface ICalling
    {
        int Call(delegate*<int> function);
    }

    public interface INamed
    {
        string Name();
    }

    public class Calling : ICalling, INamed
    {
        public virtual string Name() => "calling";
        public virtual int Call(delegate*<int> function) => function();
    }

    public class FinalCalling : ICalling, INamed
    {
        public virtual string Name() => "calling";
        public int Call(delegate*<int> function) => function();
    }

    public class ExplicitCalling : ICalling, INamed
    {
        public virtual string Name() => "calling";
        int ICalling.Call(delegate*<int> function) => function();
    }

    public class CallingMixin : Calling, IAdvice;

    public class Shapes
    {
        public virtual delegate*<int> Result() => &Five;

        public virtual void Array(delegate*<void>[] functions)
        {
        }

        public virtual void Reference(ref delegate*<void> function)
        {
        }

        public virtual void PointerTo(delegate*<void>* function)
        {
        }

        public virtual void Unmanaged(delegate* unmanaged[Cdecl]<int> function)
        {
        }

        public virtual void Generic<T>(T item, delegate*<T, void> function)
        {
        }

        public virtual void InATypeArgument(List<delegate*<void>[]> functions)
        {
        }

        public virtual void AfterOthers(int[,] grid, in nint handle, KeyValuePair<nint, string> pair, decimal amount,
            List<string[]> names, delegate*<nint, void> function)
        {
        }
    }

    public interface INativeIntegers
    {
        nint Same(nint value);
    }

    public class NativeIntegers : INativeIntegers
    {
        public virtual nint Same(nint value) => value;
        public virtual IntPtr[] All(ref UIntPtr count, IntPtr[] values) => values;

        public virtual int Mixed<T>(int[,] grid, ref nint handle, KeyValuePair<nint, T> pair, decimal amount,
            List<nint[]> handles, nint last) => grid.Length;
    }

    public interface IHandler<in T>
    {
        void Handle(T item);
    }

    public class Handler<T> : IHandler<T>
    {
        public virtual void Handle(T item)
        {
        }
    }

    public class FunctionsHandler : Handler<delegate*<void>[]>;

    public interface ICountingHandler<in T>
    {
        void Handle(T item);
        int Count();
    }

    public class CountingHandler<T> : ICountingHandler<T>
    {
        public virtual void Handle(T item)
        {
        }

        public virtual int Count() => 3;
    }

    public class InheritedCount : CountingHandler<delegate*<void>[]>;

    public class OwnCount : ICountingHandler<delegate*<void>[]>
    {
        public virtual void Handle(delegate*<void>[] item)
        {
        }

        public virtual int Count() => 3;
    }

    public class CountingBase<T>
    {
        public virtual int Count() => 3;
    }

    public class InheritedBaseCount : CountingBase<delegate*<void>[]>;

    public class Constructed
    {
        public Constructed()
        {
        }

        public Constructed(delegate*<int> function)
        {
        }

        public virtual string Name() => "constructed";
    }

    public class OnlyConstructed
    {
        public OnlyConstructed(delegate*<int> function)
        {
        }
    }

    public enum ProxyKind
    {
        Decorator,
        Inheritance
    }

    public enum Addition
    {
        Advice,
        Advisor,
        Advisors,
        Replacement
    }

    public enum Implementation
    {
        Virtual,
        NotVirtual,
        Explicit
    }

    [Test]
    public void AProxyOfTheInterfaceCannotBeMade([Values] bool introduction, [Values] bool advised)
    {
        ProxyFactory factory = introduction ? new ProxyFactory { Target = new object() } : new ProxyFactory(new Calling());
        if (introduction)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor(new CallingMixin()));
        }

        factory.AddAdvisor(Advisor(new NopInterceptor(), advised ? "*" : "Name"));

        Assert.That(() => factory.GetProxy(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Call").And.Message.Contains("function pointer")
            .And.Message.Contains("ProxyTargetType").And.Message.Contains("without aspects"));
    }

    [Test]
    public void AClassProxyLeavesTheMethodToTheClass([Values] ProxyKind kind, [Values] Implementation implementation)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, NewCalling(implementation), Advisor(interceptor, "Name"));

        Assert.That(((ICalling) proxy).Call(&Five), Is.EqualTo(5));
        if (proxy is Calling calling)
        {
            Assert.That(calling.Call(&Five), Is.EqualTo(5));
        }

        Assert.That(((INamed) proxy).Name(), Is.EqualTo("calling"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void AnAdviceThatAppliesRefusesTheClassProxy([Values] ProxyKind kind, [Values] Implementation implementation)
    {
        // a wildcard, because an explicit implementation has the name of its interface in front
        Assert.That(() => CreateProxy(kind, NewCalling(implementation), Advisor(new NopInterceptor(), "*Call")),
            Throws.TypeOf<AopConfigException>().With.Message.Contains("Call").And.Message.Contains("function pointer")
                .And.Message.Contains("attribute").And.Message.Contains("without aspects"));
    }

    [Test]
    public void AnAdviceAddedToAClassProxyIsNotLost(
        [Values] ProxyKind kind, [Values] Implementation implementation, [Values] Addition addition)
    {
        NameMatchMethodPointcutAdvisor ofName = Advisor(new NopInterceptor(), "Name");
        IAdvised proxy = (IAdvised) CreateProxy(kind, NewCalling(implementation), ofName);
        NameMatchMethodPointcutAdvisor ofCall = Advisor(new NopInterceptor(), "*Call");

        Assert.That(() => Add(proxy, addition, ofName, ofCall), Throws.TypeOf<AopConfigException>().With.Message.Contains("Call"));
        Assert.That(proxy.Advisors, Is.EqualTo(new[] { ofName }));
        Assert.That(() => proxy.AddAdvisor(Advisor(new NopInterceptor(), "ToString")), Throws.Nothing);
    }

    [Test]
    public void AFunctionPointerFromAGenericBaseClassIsSeen()
    {
        Assert.That(
            () => CreateProxy(ProxyKind.Decorator, new FunctionsHandler(), Advisor(new NopInterceptor(), "ToString")),
            Throws.Nothing);
        Assert.That(
            () => CreateProxy(ProxyKind.Decorator, new FunctionsHandler(), Advisor(new NopInterceptor(), "Handle")),
            Throws.TypeOf<AopConfigException>().With.Message.Contains("Handle"));
        Assert.That(
            () => new ProxyFactory(new FunctionsHandler()).GetProxy(),
            Throws.TypeOf<NotSupportedException>().With.Message.Contains("Handle"));
    }

    [Test]
    public void AnotherMethodBesideAFunctionPointerInATypeArgument([Values] ProxyKind kind, [Values] bool inherited)
    {
        object target = inherited ? new InheritedCount() : new OwnCount();

        object proxy = CreateProxy(kind, target, Advisor(new NopInterceptor(), "ToString"));

        Assert.That(((ICountingHandler<delegate*<void>[]>) proxy).Count(), Is.EqualTo(3));
    }

    [Test]
    public void AnAdviceRunsForThatMethodWhereTheClassItselfDeclaresIt([Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();

        object proxy = CreateProxy(kind, new OwnCount(), Advisor(interceptor, "Count"));

        Assert.That(((ICountingHandler<delegate*<void>[]>) proxy).Count(), Is.EqualTo(3));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void AMethodDeclaredByAGenericClassOfFunctionPointersStaysWithTheClass([Values] bool withInterface)
    {
        object target = withInterface ? new InheritedCount() : new InheritedBaseCount();

        Assert.That(
            () => CreateProxy(ProxyKind.Decorator, target, Advisor(new NopInterceptor(), "ToString")),
            Throws.Nothing);
        Assert.That(
            () => CreateProxy(ProxyKind.Decorator, target, Advisor(new NopInterceptor(), "Count")),
            Throws.TypeOf<AopConfigException>().With.Message.Contains("Count"));
    }

    [Test]
    public void AGenericTypeOfFunctionPointersHasNoClassProxy([Values] ProxyKind kind)
    {
        Assert.That(
            () => CreateProxy(kind, new CountingHandler<delegate*<void>[]>(), Advisor(new NopInterceptor(), "ToString")),
            Throws.TypeOf<NotSupportedException>()
                .With.Message.Contains("function pointer").And.Message.Contains("Derive a class"));
    }

    [Test]
    public void AConstructorWithAFunctionPointerIsLeftOut()
    {
        NopInterceptor interceptor = new();

        Constructed proxy = (Constructed) CreateProxy(ProxyKind.Inheritance, new Constructed(), Advisor(interceptor, "Name"));

        Assert.That(proxy.Name(), Is.EqualTo("constructed"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void AClassWithOnlySuchAConstructorHasNoInheritanceProxy()
    {
        ProxyFactory factory = new(new OnlyConstructed(&Five));

        Assert.That(() => new InheritanceAopProxyTypeBuilder(factory).BuildProxyType(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("OnlyConstructed").And.Message.Contains("constructor").And.Message.Contains("function pointer"));
    }

    [Test]
    public void EveryShapeOfAFunctionPointerIsSeen(
        [Values] ProxyKind kind,
        [Values(nameof(Shapes.Result), nameof(Shapes.Array), nameof(Shapes.Reference), nameof(Shapes.PointerTo),
            nameof(Shapes.Unmanaged), nameof(Shapes.Generic), nameof(Shapes.InATypeArgument), nameof(Shapes.AfterOthers))]
        string method)
    {
        // the proxy without advice comes first: its type can be cached, and the advice is checked all the same
        Assert.That(() => CreateProxy(kind, new Shapes(), Advisor(new NopInterceptor(), "ToString")), Throws.Nothing);

        Assert.That(() => CreateProxy(kind, new Shapes(), Advisor(new NopInterceptor(), method)),
            Throws.TypeOf<AopConfigException>().With.Message.Contains(method));
    }

    [Test]
    public void APlainNativeIntegerIsAdvised([Values] ProxyKind kind)
    {
        NopInterceptor interceptor = new();
        NativeIntegers proxy = (NativeIntegers) CreateProxy(kind, new NativeIntegers(), Advisor(interceptor, "*"));
        nint handle = 3;
        UIntPtr count = UIntPtr.Zero;

        Assert.That(proxy.Same(handle), Is.EqualTo(handle));
        Assert.That(proxy.All(ref count, [handle]), Is.EqualTo(new[] { handle }));
        Assert.That(proxy.Mixed<string>(new int[1, 2], ref handle, default, 1m, [], handle), Is.EqualTo(2));
        Assert.That(interceptor.Count, Is.EqualTo(3));
    }

    [Test]
    public void APlainNativeIntegerOfAnInterfaceIsAdvised()
    {
        NopInterceptor interceptor = new();
        ProxyFactory factory = new(new NativeIntegers());
        factory.AddAdvice(interceptor);
        INativeIntegers proxy = (INativeIntegers) factory.GetProxy();

        Assert.That(proxy.Same(3), Is.EqualTo((nint) 3));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    private sealed class SomeAdvisors(params IAdvisor[] advisors) : IAdvisors
    {
        public IList<IAdvisor> Advisors { get; set; } = advisors;
    }

    private static void Add(IAdvised proxy, Addition addition, IAdvisor present, IAdvisor added)
    {
        switch (addition)
        {
            case Addition.Advice:
                // advice without a pointcut applies to every method
                proxy.AddAdvice(new NopInterceptor());
                break;
            case Addition.Advisor:
                proxy.AddAdvisor(added);
                break;
            case Addition.Advisors:
                // none of them is added where one is refused
                proxy.AddAdvisors(new SomeAdvisors(Advisor(new NopInterceptor(), "ToString"), added));
                break;
            default:
                proxy.ReplaceAdvisor(present, added);
                break;
        }
    }

    private static int Five() => 5;

    private static object NewCalling(Implementation implementation)
    {
        return implementation switch
        {
            Implementation.Virtual => new Calling(),
            Implementation.NotVirtual => new FinalCalling(),
            _ => new ExplicitCalling()
        };
    }

    private static NameMatchMethodPointcutAdvisor Advisor(NopInterceptor interceptor, string mappedName)
    {
        return new NameMatchMethodPointcutAdvisor(interceptor) { MappedName = mappedName };
    }

    private static object CreateProxy(ProxyKind kind, object target, IAdvisor advisor)
    {
        ProxyFactory factory = new(target) { ProxyTargetType = kind == ProxyKind.Decorator };
        factory.AddAdvisor(advisor);
        if (kind == ProxyKind.Decorator)
        {
            return factory.GetProxy();
        }

        Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
        ExpressionEvaluator.GetValue(factory, "Activate()");
        return ((IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory])).GetProxy();
    }
}
