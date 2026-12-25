using System.Reflection;
using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Aop.Support;

/// <summary>
/// Unions of a pointcut that looks at the arguments of a call with one that does not.
/// </summary>
[TestFixture]
public class UnionPointcutTests
{
    public enum Composition
    {
        Pointcuts,
        MethodMatchers
    }

    [Test]
    public void EachHalfMatchesByItself(
        [Values] Composition composition,
        [Values] bool staticHalfFirst)
    {
        var cancel = new NameMatchMethodPointcut { MappedName = nameof(IOrders.Cancel) };
        var large = new LargeAmount();

        var advice = new CountingInterceptor();
        IOrders orders = Proxy(Compose(composition, cancel, Pointcut(large), staticHalfFirst), advice);

        orders.Place(5);
        Assert.That(advice.Calls, Is.Empty);

        orders.Place(5000);
        orders.Cancel("late");
        orders.Ship();

        Assert.That(advice.Calls, Is.EqualTo(new[] { "Place", "Cancel" }));
    }

    [Test]
    public void TwoHalvesThatLookAtTheArguments([Values] Composition composition)
    {
        var advice = new CountingInterceptor();
        IOrders orders = Proxy(Compose(composition, Pointcut(new LargeAmount()), Pointcut(new GivenReason()), true), advice);

        orders.Place(5);
        orders.Cancel("");
        Assert.That(advice.Calls, Is.Empty);

        orders.Place(5000);
        orders.Cancel("late");

        Assert.That(advice.Calls, Is.EqualTo(new[] { "Place", "Cancel" }));
    }

    [Test]
    public void AHalfThatDoesNotMatchTheClassCanNotAnswerForTheOther([Values] bool looksAtArguments)
    {
        var otherClass = new RootTypeFilter(typeof(string));
        var halfOfAnotherClass = looksAtArguments
            ? new ComposablePointcut(otherClass, new AnyReason())
            : new ComposablePointcut(otherClass, new NameMatchMethodPointcut { MappedName = nameof(IOrders.Cancel) });
        var advice = new CountingInterceptor();
        IOrders orders = Proxy(Pointcuts.Union(halfOfAnotherClass, Pointcut(new GivenReason())), advice);

        orders.Cancel("");
        Assert.That(advice.Calls, Is.Empty);

        orders.Cancel("late");
        Assert.That(advice.Calls, Is.EqualTo(new[] { "Cancel" }));
    }

    private static IPointcut Pointcut(IMethodMatcher matcher) => new ComposablePointcut(new RootTypeFilter(typeof(object)), matcher);

    private static IPointcut Compose(Composition composition, IPointcut first, IPointcut second, bool inOrder)
    {
        (IPointcut a, IPointcut b) = inOrder ? (first, second) : (second, first);

        return composition == Composition.Pointcuts
            ? Pointcuts.Union(a, b)
            : Pointcut(MethodMatchers.Union(a.MethodMatcher, b.MethodMatcher));
    }

    private static IOrders Proxy(IPointcut pointcut, IInterceptor advice)
    {
        var factory = new ProxyFactory(new Orders());
        factory.AddAdvisor(new DefaultPointcutAdvisor(pointcut, (IMethodInterceptor) advice));
        return (IOrders) factory.GetProxy();
    }

    public interface IOrders
    {
        void Place(int amount);
        void Cancel(string reason);
        void Ship();
    }

    private sealed class Orders : IOrders
    {
        public void Place(int amount)
        {
        }

        public void Cancel(string reason)
        {
        }

        public void Ship()
        {
        }
    }

    private sealed class CountingInterceptor : IMethodInterceptor
    {
        public List<string> Calls { get; } = [];

        public object Invoke(IMethodInvocation invocation)
        {
            Calls.Add(invocation.Method.Name);
            return invocation.Proceed();
        }
    }

    // Reads the arguments of Place, so it fails if it is asked about another method.
    private sealed class LargeAmount : DynamicMethodMatcher
    {
        public override bool Matches(MethodInfo method, Type targetType) => method.Name == nameof(IOrders.Place);

        public override bool Matches(MethodInfo method, Type targetType, object[] args) => (int) args[0] > 1000;
    }

    private sealed class AnyReason : DynamicMethodMatcher
    {
        public override bool Matches(MethodInfo method, Type targetType) => method.Name == nameof(IOrders.Cancel);

        public override bool Matches(MethodInfo method, Type targetType, object[] args) => true;
    }

    private sealed class GivenReason : DynamicMethodMatcher
    {
        public override bool Matches(MethodInfo method, Type targetType) => method.Name == nameof(IOrders.Cancel);

        public override bool Matches(MethodInfo method, Type targetType, object[] args) => ((string) args[0]).Length > 0;
    }
}
