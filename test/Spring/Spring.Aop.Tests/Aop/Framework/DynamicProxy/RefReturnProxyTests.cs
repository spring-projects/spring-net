using System.Runtime.CompilerServices;
using NUnit.Framework;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Methods that return by reference go straight to the target. An interceptor can't work with a reference.
/// </summary>
[TestFixture]
public class RefReturnProxyTests
{
    public enum ProxyKind
    {
        Composition,
        Decorator,
        DecoratorOfFinalMethods,
        Inheritance,
        InheritanceOfFinalMethods,
        InheritanceOfExplicitImplementations,
        Introduction,
        CompositionOfExplicitImplementations,
        DecoratorOfExplicitImplementations,
        IntroductionOfExplicitImplementations
    }

    public interface IStore<T>
    {
        ref readonly T Item();
    }

    public interface IShelf : IStore<string>
    {
        [IndexerName("Number")]
        ref int this[int index] { get; }
        ref readonly T Peek<T>(T[] items);
        ref int Stock();
        ref string Label();
        ref readonly int Limit();
        ref readonly int Slot(in int index);
        ref T First<T>(T[] items);
        ref int Sold { get; }
        ref readonly int Price { get; }
        int Count();
        void Change(int value);
    }

    public class Shelf : IShelf
    {
        private readonly int[] _slots = [7, 8];
        private int _stock = 1;
        private string _label = "new";
        private int _limit = 10;
        private int _sold;
        private int _price = 100;
        private string _item = "none";

        [IndexerName("Number")]
        public virtual ref int this[int index] => ref _slots[index];
        public virtual ref readonly string Item() => ref _item;
        public virtual ref readonly T Peek<T>(T[] items) => ref items[0];
        public virtual ref int Stock() => ref _stock;
        public virtual ref string Label() => ref _label;
        public virtual ref readonly int Limit() => ref _limit;
        public virtual ref readonly int Slot(in int index) => ref _slots[index];
        public virtual ref T First<T>(T[] items) => ref items[0];
        public virtual ref int Sold => ref _sold;
        public virtual ref readonly int Price => ref _price;
        public virtual int Count() => _stock;
        public virtual void Change(int value)
        {
            _limit = _price = _slots[1] = value;
            _item = value.ToString();
        }
    }

    public class FinalShelf : IShelf
    {
        private readonly int[] _slots = [7, 8];
        private int _stock = 1;
        private string _label = "new";
        private int _limit = 10;
        private int _sold;
        private int _price = 100;
        private string _item = "none";

        [IndexerName("Number")]
        public ref int this[int index] => ref _slots[index];
        public ref readonly string Item() => ref _item;
        public ref readonly T Peek<T>(T[] items) => ref items[0];
        public ref int Stock() => ref _stock;
        public ref string Label() => ref _label;
        public ref readonly int Limit() => ref _limit;
        public ref readonly int Slot(in int index) => ref _slots[index];
        public ref T First<T>(T[] items) => ref items[0];
        public ref int Sold => ref _sold;
        public ref readonly int Price => ref _price;
        public int Count() => _stock;
        public void Change(int value)
        {
            _limit = _price = _slots[1] = value;
            _item = value.ToString();
        }
    }

    public class ExplicitShelf : IShelf
    {
        private readonly int[] _slots = [7, 8];
        private int _stock = 1;
        private string _label = "new";
        private int _limit = 10;
        private int _sold;
        private int _price = 100;
        private string _item = "none";

        ref int IShelf.this[int index] => ref _slots[index];
        ref readonly string IStore<string>.Item() => ref _item;
        ref readonly T IShelf.Peek<T>(T[] items) => ref items[0];
        ref int IShelf.Stock() => ref _stock;
        ref string IShelf.Label() => ref _label;
        ref readonly int IShelf.Limit() => ref _limit;
        ref readonly int IShelf.Slot(in int index) => ref _slots[index];
        ref T IShelf.First<T>(T[] items) => ref items[0];
        ref int IShelf.Sold => ref _sold;
        ref readonly int IShelf.Price => ref _price;
        int IShelf.Count() => _stock;

        void IShelf.Change(int value)
        {
            _limit = _price = _slots[1] = value;
            _item = value.ToString();
        }
    }

    public class ShelfMixin : Shelf, AopAlliance.Aop.IAdvice;

    public class ExplicitShelfMixin : ExplicitShelf, AopAlliance.Aop.IAdvice;

    [Test]
    public void WithoutAdviceAMethodReturnsTheReferenceOfTheTarget([Values] ProxyKind kind)
    {
        var (proxy, target) = CreateShelfProxy(kind);

        ref int stock = ref proxy.Stock();
        stock = 5;
        Assert.That(target.Count(), Is.EqualTo(5));

        ref string label = ref proxy.Label();
        label = "sale";
        Assert.That(target.Label(), Is.EqualTo("sale"));

        ref readonly int limit = ref proxy.Limit();
        ref readonly int price = ref proxy.Price;
        target.Change(20);
        Assert.That(new[] { limit, price }, Is.EqualTo(new[] { 20, 20 }));

        ref readonly int slot = ref proxy.Slot(1);
        target.Change(30);
        Assert.That(slot, Is.EqualTo(30));

        int[] numbers = [1, 2];
        proxy.First(numbers) = 3;
        Assert.That(numbers[0], Is.EqualTo(3));

        string[] names = ["a"];
        proxy.First(names) = "b";
        Assert.That(names[0], Is.EqualTo("b"));

        ref int sold = ref proxy.Sold;
        sold = 4;
        Assert.That(target.Sold, Is.EqualTo(4));

        proxy[0] = 9;
        Assert.That(target[0], Is.EqualTo(9));

        if (CallsModifiedGenericMethod(kind))
        {
            ref readonly int peeked = ref proxy.Peek(numbers);
            numbers[0] = 4;
            Assert.That(peeked, Is.EqualTo(4));
        }
        else
        {
            AssertNoSuchMethod("Peek", () => proxy.Peek(numbers));
        }

        if (CallsGenericInterface(kind))
        {
            AssertNoSuchMethod("Item", () => proxy.Item());
        }
        else
        {
            ref readonly string item = ref proxy.Item();
            target.Change(40);
            Assert.That(item, Is.EqualTo("40"));
        }
    }

    [Test]
    public void AnAdviceThatAppliesMakesTheCallThrow([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        var (proxy, _) = CreateShelfProxy(kind, new DefaultPointcutAdvisor(advice));

        AssertRefused("Stock", () => proxy.Stock());
        AssertRefused("Label", () => proxy.Label());
        AssertRefused("Limit", () => proxy.Limit());
        AssertRefused("Slot", () => proxy.Slot(1));
        AssertRefused("First", () => proxy.First(new[] { 1 }));
        AssertRefused("get_Sold", () => _ = proxy.Sold);
        AssertRefused("get_Price", () => _ = proxy.Price);
        AssertRefused("get_Number", () => _ = proxy[0]);
        if (CallsModifiedGenericMethod(kind))
        {
            AssertRefused("Peek", () => proxy.Peek(new[] { 1 }));
        }
        else
        {
            AssertNoSuchMethod("Peek", () => proxy.Peek(new[] { 1 }));
        }

        if (CallsGenericInterface(kind))
        {
            AssertNoSuchMethod("Item", () => proxy.Item());
        }
        else
        {
            AssertRefused("Item", () => proxy.Item());
        }

        Assert.That(advice.Count, Is.Zero);

        Assert.That(proxy.Count(), Is.EqualTo(1));
        Assert.That(advice.Count, Is.EqualTo(1));
    }

    [Test]
    public void AnAdviceAddedLaterMakesTheCallThrow([Values] ProxyKind kind)
    {
        var (proxy, _) = CreateShelfProxy(kind);
        proxy.Stock() = 2;

        ((IAdvised) proxy).AddAdvice(new NopInterceptor());

        AssertRefused("Stock", () => proxy.Stock());
    }

    [Test]
    public void AnAdviceThatDoesNotApplyLeavesTheReference([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        // a wildcard, because an explicit implementation has the name of its interface in front
        var (proxy, _) = CreateShelfProxy(kind, new NameMatchMethodPointcutAdvisor(advice) { MappedName = "*Count" });

        proxy.Stock() = 6;

        Assert.That(proxy.Count(), Is.EqualTo(6));
        Assert.That(advice.Count, Is.EqualTo(1));
    }

    [Test]
    public void TheTargetIsReleasedAsForOtherMethods([Values] bool proxyTargetType, [Values] bool advised)
    {
        MockTargetSource targetSource = new();
        targetSource.SetTarget(new Shelf());
        ProxyFactory factory = new() { ProxyTargetType = proxyTargetType };
        factory.AddInterface(typeof(IShelf));
        factory.TargetSource = targetSource;
        if (advised)
        {
            factory.AddAdvice(new NopInterceptor());
        }

        IShelf proxy = (IShelf) factory.GetProxy();

        if (advised)
        {
            AssertRefused("Stock", () => proxy.Stock());
        }
        else
        {
            proxy.Stock() = 2;
        }

        targetSource.Verify();
        Assert.That(targetSource.releases, Is.EqualTo(1));
    }

    private static void AssertRefused(string method, Action call)
    {
        Assert.That(() => call(), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains(method).And.Message.Contains("returns by reference"));
    }

    /// <summary>
    /// A generic method, or a method of a generic type, that returns 'ref readonly': the Reflection.Emit of .NET
    /// Framework can't make such a call, with or without advice.
    /// </summary>
    private static void AssertNoSuchMethod(string method, Action call)
    {
        Assert.That(() => call(), Throws.TypeOf<MissingMethodException>(), method);
    }

    /// <summary>
    /// Whether the proxy can call a generic method that returns 'ref readonly'. On .NET Framework, only an inheritance
    /// proxy of explicit implementations can.
    /// </summary>
    private static bool CallsModifiedGenericMethod(ProxyKind kind)
    {
#if NETFRAMEWORK
        return kind == ProxyKind.InheritanceOfExplicitImplementations;
#else
        return true;
#endif
    }

    /// <summary>
    /// On .NET Framework, whether the proxy can't call <see cref="IStore{T}.Item"/>: it calls it through the generic
    /// interface. A proxy that derives from the class, and overrides its methods, calls the method of the class, which
    /// is not generic.
    /// </summary>
    private static bool CallsGenericInterface(ProxyKind kind)
    {
#if NETFRAMEWORK
        return kind is not (ProxyKind.Decorator or ProxyKind.Inheritance or ProxyKind.InheritanceOfFinalMethods
            or ProxyKind.InheritanceOfExplicitImplementations);
#else
        return false;
#endif
    }

    /// <returns>The proxy, and the object whose variables it returns: for an inheritance proxy, itself.</returns>
    private static (IShelf Proxy, IShelf Target) CreateShelfProxy(ProxyKind kind, params IAdvisor[] advisors)
    {
        ProxyFactory factory = kind switch
        {
            ProxyKind.Introduction or ProxyKind.IntroductionOfExplicitImplementations => new ProxyFactory { Target = new object() },
            ProxyKind.CompositionOfExplicitImplementations or ProxyKind.DecoratorOfExplicitImplementations
                or ProxyKind.InheritanceOfExplicitImplementations => new ProxyFactory(new ExplicitShelf()),
            ProxyKind.DecoratorOfFinalMethods or ProxyKind.InheritanceOfFinalMethods => new ProxyFactory(new FinalShelf()),
            _ => new ProxyFactory(new Shelf())
        };
        factory.ProxyTargetType = kind is ProxyKind.Decorator or ProxyKind.DecoratorOfFinalMethods or ProxyKind.DecoratorOfExplicitImplementations;

        IShelf mixin = kind switch
        {
            ProxyKind.Introduction => new ShelfMixin(),
            ProxyKind.IntroductionOfExplicitImplementations => new ExplicitShelfMixin(),
            _ => null
        };
        if (mixin != null)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor((AopAlliance.Aop.IAdvice) mixin));
        }

        foreach (IAdvisor advisor in advisors)
        {
            factory.AddAdvisor(advisor);
        }

        if (kind is ProxyKind.Inheritance or ProxyKind.InheritanceOfFinalMethods or ProxyKind.InheritanceOfExplicitImplementations)
        {
            Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
            ExpressionEvaluator.GetValue(factory, "Activate()");
            IAopProxy aopProxy = (IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory]);
            IShelf self = (IShelf) aopProxy.GetProxy();
            return (self, self);
        }

        IShelf proxy = (IShelf) factory.GetProxy();
        return (proxy, mixin ?? (IShelf) factory.TargetSource.GetTarget());
    }
}
