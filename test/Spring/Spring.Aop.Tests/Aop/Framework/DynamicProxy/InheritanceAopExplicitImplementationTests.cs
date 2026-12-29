using System.Reflection;
using NUnit.Framework;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;
using Spring.Util;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// An inheritance proxy calls the private method behind an explicit implementation of an interface.
/// </summary>
[TestFixture]
public class InheritanceAopExplicitImplementationTests
{
    public interface IShop<T>
    {
        T Name { get; set; }
        event EventHandler Closed;
        int Count();
        string Tag<TItem>(TItem item);
        string Show<TItem>(in TItem item);
        int Add(in int extra);
        ref readonly int Front(in int offset);
        void Close();
    }

    [Serializable]
    public class Till : IShop<string>
    {
        private string _name = "till";
        private int _front = 40;
        private EventHandler _closed;

        public int Closings;

        public virtual int Count() => 1;

        string IShop<string>.Name
        {
            get => _name;
            set => _name = value;
        }

        event EventHandler IShop<string>.Closed
        {
            add => _closed += value;
            remove => _closed -= value;
        }

        int IShop<string>.Count() => 7;
        string IShop<string>.Tag<TItem>(TItem item) => $"{typeof(TItem).Name} {item}";
        string IShop<string>.Show<TItem>(in TItem item) => $"{typeof(TItem).Name} {item}";
        int IShop<string>.Add(in int extra) => 7 + extra;

        ref readonly int IShop<string>.Front(in int offset)
        {
            _front += offset;
            return ref _front;
        }

        void IShop<string>.Close()
        {
            Closings++;
            _closed?.Invoke(this, EventArgs.Empty);
        }
    }

    public class Branch : Till;

    [Serializable]
    public class Crate<T> : IShop<T>
    {
        private T _name;
        private int _front = 40;
        private EventHandler _closed;

        public int Closings;

        public virtual int Count() => 1;

        T IShop<T>.Name
        {
            get => _name;
            set => _name = value;
        }

        event EventHandler IShop<T>.Closed
        {
            add => _closed += value;
            remove => _closed -= value;
        }

        int IShop<T>.Count() => 7;
        string IShop<T>.Tag<TItem>(TItem item) => $"{typeof(TItem).Name} {item}";
        string IShop<T>.Show<TItem>(in TItem item) => $"{typeof(TItem).Name} {item}";
        int IShop<T>.Add(in int extra) => 7 + extra;

        ref readonly int IShop<T>.Front(in int offset)
        {
            _front += offset;
            return ref _front;
        }

        void IShop<T>.Close()
        {
            Closings++;
            _closed?.Invoke(this, EventArgs.Empty);
        }
    }

    public enum Advice
    {
        None,
        ThatDoesNotApply,
        ThatApplies,
        ThatIsAddedLater
    }

    [Test]
    public void ACallReachesTheClass(
        [Values(typeof(Till), typeof(Branch), typeof(Crate<string>))] Type targetType,
        [Values] Advice advice)
    {
        NopInterceptor interceptor = new();
        AdvisedSupport advised = new(Activator.CreateInstance(targetType));
        if (advice == Advice.ThatApplies)
        {
            advised.AddAdvice(interceptor);
        }
        else if (advice == Advice.ThatDoesNotApply)
        {
            advised.AddAdvisor(new NameMatchMethodPointcutAdvisor(interceptor) { MappedName = "Nothing" });
        }

        object proxy = CreateProxy(advised);
        IShop<string> shop = (IShop<string>) proxy;
        int closed = 0;
        EventHandler handler = (_, _) => closed++;

        shop.Name = "corner";
        Assert.That(shop.Name, Is.EqualTo("corner"));
        Assert.That(shop.Count(), Is.EqualTo(7));
        Assert.That(shop.Tag(5), Is.EqualTo("Int32 5"));
        Assert.That(shop.Tag("five"), Is.EqualTo("String five"));
        Assert.That(shop.Show(6), Is.EqualTo("Int32 6"));
        Assert.That(shop.Show("six"), Is.EqualTo("String six"));
        Assert.That(shop.Add(3), Is.EqualTo(10));
        shop.Closed += handler;
        shop.Close();
        shop.Closed -= handler;
        shop.Close();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(interceptor.Count, Is.EqualTo(advice == Advice.ThatApplies ? 12 : 0));

        // The public method with the name of an explicit one. An inheritance proxy overrides the methods that the class
        // itself declares, so the one that Branch inherits gets no advice.
        Assert.That(proxy.GetType().GetMethod("Count")!.Invoke(proxy, null), Is.EqualTo(1));
        int calls = targetType == typeof(Branch) ? 12 : 13;
        Assert.That(interceptor.Count, Is.EqualTo(advice == Advice.ThatApplies ? calls : 0));

        if (advice == Advice.ThatIsAddedLater)
        {
            ((IAdvised) proxy).AddAdvice(interceptor);

            Assert.That(shop.Count(), Is.EqualTo(7));
            Assert.That(interceptor.Count, Is.EqualTo(1));
        }
    }

    [Test]
    public void AMethodThatReturnsByReferenceReturnsTheReferenceOfTheClass(
        [Values(typeof(Till), typeof(Crate<string>))] Type targetType)
    {
        IShop<string> shop = (IShop<string>) CreateProxy(new AdvisedSupport(Activator.CreateInstance(targetType)));

        ref readonly int front = ref shop.Front(1);
        shop.Front(1);

        Assert.That(front, Is.EqualTo(42));
    }

    [Test]
    public void AnAdviceThatAppliesToAMethodThatReturnsByReferenceMakesTheCallThrow(
        [Values(typeof(Till), typeof(Crate<string>))] Type targetType)
    {
        AdvisedSupport advised = new(Activator.CreateInstance(targetType));
        advised.AddAdvice(new NopInterceptor());
        IShop<string> shop = (IShop<string>) CreateProxy(advised);

        Assert.That(() => { shop.Front(1); }, Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Front").And.Message.Contains("returns by reference"));
    }

    [Test]
    public void AnAdviceThatDecidesAtTheCallOrIsAddedLaterRuns([Values(typeof(Till), typeof(Crate<string>))] Type targetType)
    {
        NopInterceptor atTheCall = new();
        AdvisedSupport advised = new(Activator.CreateInstance(targetType));
        advised.AddAdvisor(new OnlyForTwo { Advice = atTheCall });
        object proxy = CreateProxy(advised);
        IShop<string> shop = (IShop<string>) proxy;

        Assert.That(shop.Add(1), Is.EqualTo(8));
        Assert.That(shop.Add(2), Is.EqualTo(9));
        Assert.That(atTheCall.Count, Is.EqualTo(1));

        NopInterceptor later = new();
        ((IAdvised) proxy).AddAdvice(later);

        Assert.That(shop.Count(), Is.EqualTo(7));
        Assert.That(later.Count, Is.EqualTo(1));
    }

    public class OnlyForTwo : DynamicMethodMatcherPointcutAdvisor
    {
        public override bool Matches(MethodInfo method, Type targetType, object[] args) => args is { Length: 1 } && args[0] is 2;
    }

    [Serializable]
    public class Diary : IShop<string>
    {
        public Diary()
        {
            IShop<string> self = this;
            self.Name = "diary";
            Opened = self.Count() + self.Tag(1).Length + self.Add(1) + self.Front(0);
        }

        public int Opened { get; }

        string IShop<string>.Name { get; set; }

        event EventHandler IShop<string>.Closed
        {
            add { }
            remove { }
        }

        int IShop<string>.Count() => 7;
        string IShop<string>.Tag<TItem>(TItem item) => item.ToString();
        string IShop<string>.Show<TItem>(in TItem item) => item.ToString();
        int IShop<string>.Add(in int extra) => extra;

        private readonly int _front = 100;

        ref readonly int IShop<string>.Front(in int offset) => ref _front;

        void IShop<string>.Close()
        {
        }
    }

    [Test]
    public void AConstructorCallsTheClassWithoutAdvice()
    {
        NopInterceptor interceptor = new();
        AdvisedSupport advised = new(new Diary());
        advised.AddAdvice(interceptor);

        Diary diary = (Diary) CreateProxy(advised);

        Assert.That(diary.Opened, Is.EqualTo(109));
        Assert.That(((IShop<string>) diary).Name, Is.EqualTo("diary"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    [Test]
    public void ADeserializedProxyCallsTheClass([Values(typeof(Till), typeof(Crate<string>))] Type targetType, [Values] bool advise)
    {
        AdvisedSupport advised = new(Activator.CreateInstance(targetType));
        if (advise)
        {
            advised.AddAdvice(new SerializableNopInterceptor());
        }

        object proxy = CreateProxy(advised);

        IShop<string> copy = (IShop<string>) SerializationTestUtils.SerializeAndDeserialize(proxy);

        Assert.That(copy.Count(), Is.EqualTo(7));
        if (advise)
        {
            Assert.That(((SerializableNopInterceptor) ((IAdvised) copy).Advisors[0].Advice).Count, Is.EqualTo(1));
        }
    }

    private static object CreateProxy(AdvisedSupport advised)
    {
        Type proxyType = new InheritanceAopProxyTypeBuilder(advised).BuildProxyType();
        ExpressionEvaluator.GetValue(advised, "Activate()");
        IAopProxy proxy = (IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([advised]);
        return proxy.GetProxy();
    }
}
