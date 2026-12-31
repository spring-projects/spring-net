using AopAlliance.Aop;
using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Proxies override and implement methods with modifiers in their signature, such as those of 'in' and 'init'.
/// </summary>
[TestFixture]
public class ModifierProxyTests
{
    public enum ProxyKind
    {
        Composition,
        Decorator,
        Inheritance,
        Introduction
    }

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

    public class PaymentMixin : Payment, IAdvice;

    public interface IRepository<T>
    {
        int Save(in T item);
        int Count<TItem>(in TItem item);
        string Tag { get; init; }
    }

    public class Repository<T> : IRepository<T>
    {
        private readonly int _saved = 1;
        private readonly int _counted = 2;

        public virtual int Save(in T item) => _saved;
        public virtual int Count<TItem>(in TItem item) => _counted;
        public virtual string Tag { get; init; }
    }

    public class RepositoryMixin : Repository<int>, IAdvice;

    public class NameRepositoryMixin : Repository<string>, IAdvice;

    public class Kinds<T>
    {
        public virtual string Of<TItem>(in TItem item) => typeof(T).Name + typeof(TItem).Name;
    }

    public interface IStore<T>
    {
        string Save(in T item);
    }

    public interface IArchive<T>
    {
        string Save(in T item);
    }

    public class Records : IStore<int>, IArchive<int>
    {
        string IStore<int>.Save(in int item) => "stored";
        string IArchive<int>.Save(in int item) => "archived";
    }

    public class RecordsMixin : Records, IAdvice;

    public interface IKeys
    {
        int Count<T>(in T key);
        void Replace<T>(ref T key, T next);
    }

    public class Keys : IKeys
    {
        public virtual int Count<T>(in T key) => 2;

        public virtual void Replace<T>(ref T key, T next) => key = next;
    }

    public class KeysMixin : Keys, IAdvice;

    public interface ISpans
    {
        int Sum(in ReadOnlySpan<int> items);
        int Length(Span<int> items);
        ReadOnlySpan<char> Slice(in int start);
        ReadOnlySpan<char> Rest(int start);
    }

    public class Spans : ISpans
    {
        public virtual int Sum(in ReadOnlySpan<int> items)
        {
            int sum = 0;
            foreach (int item in items)
            {
                sum += item;
            }

            return sum;
        }

        public virtual int Length(Span<int> items) => items.Length;

        public virtual ReadOnlySpan<char> Slice(in int start) => "abc".AsSpan(start);

        public virtual ReadOnlySpan<char> Rest(int start) => "abc".AsSpan(start);
    }

    public class SpansMixin : Spans, IAdvice;

    [Test]
    public void AnAdviceRunsForEveryCall([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        object proxy = CreateProxy(kind, new Payment(), new PaymentMixin(), advice);
        IPay pay = (IPay) proxy;

        Assert.That(pay.Pay(3), Is.EqualTo(3));
        typeof(IPay).GetProperty(nameof(IPay.Id))!.SetValue(pay, "a");
        Assert.That(pay.Id, Is.EqualTo("a"));
        Assert.That(advice.Count, Is.EqualTo(3));

        if (proxy is Payment payment)
        {
            Assert.That(payment.Pay(4), Is.EqualTo(4));
            typeof(Payment).GetProperty(nameof(Payment.Id))!.SetValue(payment, "b");
            Assert.That(payment.Id, Is.EqualTo("b"));
            Assert.That(advice.Count, Is.EqualTo(6));
        }
    }

    [Test]
    public void AnInArgumentStaysAsItWas([Values] ProxyKind kind)
    {
        IPay pay = (IPay) CreateProxy(kind, new Payment(), new PaymentMixin(), new AddingInterceptor());
        int amount = 3;

        Assert.That(pay.Pay(in amount), Is.EqualTo(4));
        Assert.That(amount, Is.EqualTo(3));
    }

    [Test]
    public void AGenericMethodOrTypeWithAModifier([Values] ProxyKind kind, [Values] bool advised)
    {
        NopInterceptor advice = new();
        NameMatchMethodPointcut otherMethods = new() { MappedName = "Other" };
        object proxy = CreateProxy(kind, new Repository<int>(), new RepositoryMixin(), advice, advised ? null : otherMethods);
        IRepository<int> repository = (IRepository<int>) proxy;

        Assert.That(repository.Save(3), Is.EqualTo(1));
        Assert.That(repository.Count("a"), Is.EqualTo(2));
        typeof(IRepository<int>).GetProperty(nameof(IRepository<int>.Tag))!.SetValue(repository, "a");
        Assert.That(repository.Tag, Is.EqualTo("a"));
        Assert.That(advice.Count, Is.EqualTo(advised ? 4 : 0));

        if (proxy is Repository<int> derived)
        {
            Assert.That(derived.Save(3), Is.EqualTo(1));
            Assert.That(derived.Count(4), Is.EqualTo(2));
            Assert.That(advice.Count, Is.EqualTo(advised ? 6 : 0));
        }
    }

    [Test]
    public void AGenericTypeOfAReferenceType([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        IRepository<string> repository = (IRepository<string>) CreateProxy(kind, new Repository<string>(), new NameRepositoryMixin(), advice);

        Assert.That(repository.Save("a"), Is.EqualTo(1));
        Assert.That(repository.Count(3), Is.EqualTo(2));
        Assert.That(repository.Count("b"), Is.EqualTo(2));
        Assert.That(advice.Count, Is.EqualTo(3));
    }

    [Test]
    public void TheTypeArgumentsReachTheMethod(
        [Values(ProxyKind.Decorator, ProxyKind.Inheritance)] ProxyKind kind, [Values] bool advised)
    {
        NameMatchMethodPointcut otherMethods = new() { MappedName = "Other" };
        Kinds<string> kinds = (Kinds<string>) CreateProxy(
            kind, new Kinds<string>(), null, new NopInterceptor(), advised ? null : otherMethods);

        Assert.That(kinds.Of("a"), Is.EqualTo("StringString"));
        Assert.That(kinds.Of(3), Is.EqualTo("StringInt32"));
    }

    [Test]
    public void TwoInterfacesWithTheSameMethodKeepTheirOwn([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        object proxy = CreateProxy(kind, new Records(), new RecordsMixin(), advice);

        Assert.That(((IStore<int>) proxy).Save(1), Is.EqualTo("stored"));
        Assert.That(((IArchive<int>) proxy).Save(1), Is.EqualTo("archived"));
        Assert.That(advice.Count, Is.EqualTo(2));
    }

    [Test]
    public void AReferenceToAValueOfATypeParameter([Values] ProxyKind kind)
    {
        FirstArgumentInterceptor advice = new();
        IKeys keys = (IKeys) CreateProxy(kind, new Keys(), new KeysMixin(), advice);
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid key = first;

        keys.Replace(ref key, second);

        Assert.That(advice.Argument, Is.EqualTo(first));
        Assert.That(key, Is.EqualTo(second));

        Assert.That(keys.Count(in key), Is.EqualTo(2));
        Assert.That(advice.Argument, Is.EqualTo(second));
    }

    [Test]
    public void AByRefLikeTypeGoesStraightToTheObject([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        NameMatchMethodPointcut otherMethods = new() { MappedName = "Other" };
        ISpans spans = (ISpans) CreateProxy(kind, new Spans(), new SpansMixin(), advice, otherMethods);
        int[] items = [1, 2, 3];

        Assert.That(spans.Sum(items), Is.EqualTo(6));
        Assert.That(spans.Length(items), Is.EqualTo(3));
        Assert.That(spans.Slice(1).ToString(), Is.EqualTo("bc"));
        Assert.That(spans.Rest(2).ToString(), Is.EqualTo("c"));
        Assert.That(advice.Count, Is.Zero);
    }

    [Test]
    public void AnAdviceThatAppliesToAByRefLikeType([Values] ProxyKind kind)
    {
        NopInterceptor advice = new();
        ISpans spans = (ISpans) CreateProxy(kind, new Spans(), new SpansMixin(), advice);
        int[] items = [1, 2, 3];

#if NETFRAMEWORK
        // .NET Framework has no by-ref-like types: it boxes a span like every struct
        Assert.That(spans.Sum(items), Is.EqualTo(6));
        Assert.That(spans.Length(items), Is.EqualTo(3));
        Assert.That(spans.Slice(1).ToString(), Is.EqualTo("bc"));
        Assert.That(spans.Rest(2).ToString(), Is.EqualTo("c"));
        Assert.That(advice.Count, Is.EqualTo(4));
#else
        Assert.That(() => spans.Sum(items), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Sum").And.Message.Contains("by-ref-like"));
        Assert.That(() => spans.Length(items), Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Length").And.Message.Contains("by-ref-like"));
        Assert.That(() => { _ = spans.Slice(1); }, Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Slice").And.Message.Contains("by-ref-like"));
        Assert.That(() => { _ = spans.Rest(2); }, Throws.TypeOf<NotSupportedException>()
            .With.Message.Contains("Rest").And.Message.Contains("by-ref-like"));
        Assert.That(advice.Count, Is.Zero);
#endif
    }

    private static object CreateProxy(ProxyKind kind, object target, IAdvice mixin, IAdvice advice,
        IPointcut pointcut = null)
    {
        ProxyFactory factory = kind == ProxyKind.Introduction
            ? new ProxyFactory { Target = new object() }
            : new ProxyFactory(target);
        factory.ProxyTargetType = kind == ProxyKind.Decorator;

        if (kind == ProxyKind.Introduction)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor(mixin));
        }

        factory.AddAdvisor(new DefaultPointcutAdvisor(pointcut ?? TruePointcut.True, advice));

        if (kind == ProxyKind.Inheritance)
        {
            Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
            ExpressionEvaluator.GetValue(factory, "Activate()");
            IAopProxy aopProxy = (IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory]);
            return aopProxy.GetProxy();
        }

        return factory.GetProxy();
    }

    private sealed class FirstArgumentInterceptor : IMethodInterceptor
    {
        public object Argument { get; private set; }

        public object Invoke(IMethodInvocation invocation)
        {
            Argument = invocation.Arguments[0];
            return invocation.Proceed();
        }
    }

    private sealed class AddingInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            invocation.Arguments[0] = (int) invocation.Arguments[0] + 1;
            return invocation.Proceed();
        }
    }
}
