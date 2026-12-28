using System.Reflection;
using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Objects;

namespace Spring.Aop.Framework.Adapter;

/// <summary>
/// A proxy unwraps the <see cref="TargetInvocationException"/> of its target. One that an interceptor after the throws
/// advice throws reaches the advice as it is.
/// </summary>
[TestFixture]
public class ThrowsAdviceTargetInvocationExceptionTests
{
    [Test]
    public void TheInnerExceptionReachesTheHandlerAndTheCallerWithItsStackTrace()
    {
        Exception inner = ExceptionWithStackTrace();
        var advice = new RecordingAdvice();

        Assert.That(() => ProxyThrowing(new TargetInvocationException(inner), advice).Exceptional(null),
            Throws.Exception.SameAs(inner).And.Property(nameof(Exception.StackTrace)).Contains(nameof(ExceptionWithStackTrace)));

        Assert.That(advice.Exceptions, Is.EqualTo(new[] { inner }));
    }

    [Test]
    public void WithoutAnInnerExceptionItIsAnOrdinaryException()
    {
        var thrown = new TargetInvocationException(null);
        var advice = new RecordingAdvice();

        Assert.That(() => ProxyThrowing(thrown, advice).Exceptional(null), Throws.Exception.SameAs(thrown));

        Assert.That(advice.Exceptions, Is.EqualTo(new[] { thrown }));
    }

    private static ITestObject ProxyThrowing(Exception exception, IThrowsAdvice advice)
    {
        var factory = new ProxyFactory(new TestObject());
        factory.AddAdvice(advice);
        factory.AddAdvice(new ThrowingInterceptor(exception));
        return (ITestObject) factory.GetProxy();
    }

    private static Exception ExceptionWithStackTrace()
    {
        try
        {
            throw new ArithmeticException("Bad Math");
        }
        catch (ArithmeticException e)
        {
            return e;
        }
    }

    private sealed class ThrowingInterceptor(Exception exception) : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => throw exception;
    }

    public sealed class RecordingAdvice : IThrowsAdvice
    {
        public List<Exception> Exceptions { get; } = [];

        public void AfterThrowing(Exception exception) => Exceptions.Add(exception);
    }
}
