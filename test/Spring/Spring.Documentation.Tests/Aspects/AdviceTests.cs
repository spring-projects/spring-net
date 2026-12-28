namespace Shop.Advice
{
    public interface IPayments
    {
        decimal Pay(decimal amount);
        Task<decimal> PayAsync(decimal amount, Task bankAnswer);
    }

    public class Payments : IPayments
    {
        public decimal Pay(decimal amount)
        {
            Console.WriteLine($"pay {amount}");
            return amount switch
            {
                0 => throw new TimeoutException("no answer"),
                < 0 => throw new ArgumentException("negative"),
                _ => amount
            };
        }

        public async Task<decimal> PayAsync(decimal amount, Task bankAnswer)
        {
            await bankAnswer;
            return Pay(amount);
        }
    }
}

namespace Shop.Advice
{
    #region advice-around
    using AopAlliance.Intercept;

    public class ClosedShopInterceptor(Func<bool> isOpen) : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            if (!isOpen())
            {
                return 0m; // the method is not called
            }

            return invocation.Proceed();
        }
    }
    #endregion
}

namespace Shop.Advice
{
    #region advice-others
    using System.Reflection;
    using Spring.Aop;

    public class AskedAdvice : IMethodBeforeAdvice
    {
        public void Before(MethodInfo method, object[] args, object target)
            => Console.WriteLine($"asked for {args[0]}");
    }

    public class PaidAdvice : IAfterReturningAdvice
    {
        public void AfterReturning(object returnValue, MethodInfo method, object[] args, object target)
            => Console.WriteLine($"paid {returnValue}");
    }

    public class FailedAdvice : IThrowsAdvice
    {
        public void AfterThrowing(TimeoutException exception)
            => Console.WriteLine("the bank is slow");

        public void AfterThrowing(MethodInfo method, object[] args, object target, Exception exception)
            => Console.WriteLine($"{method.Name} failed: {exception.GetType().Name}");
    }
    #endregion

    public class BothAdvice : IMethodBeforeAdvice, IAfterReturningAdvice
    {
        public void Before(MethodInfo method, object[] args, object target) => Console.WriteLine("before");

        public void AfterReturning(object returnValue, MethodInfo method, object[] args, object target) => Console.WriteLine("after");
    }

    public class NoHandlerAdvice : IThrowsAdvice;
}

namespace Shop.Advice.Async
{
    using System.Reflection;
    using Spring.Aop;

    #region advice-async-result
    public class PaidAdvice : IAfterReturningAdvice
    {
        public void AfterReturning(object returnValue, MethodInfo method, object[] args, object target)
        {
            var amount = returnValue is Task<decimal> paid ? paid.Result : returnValue; // Result doesn't wait here
            Console.WriteLine($"paid {amount}");
        }
    }
    #endregion
}

namespace Shop.Advice
{
    using AopAlliance.Intercept;

    #region advice-async
    public class DoneInterceptor : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            var result = invocation.Proceed();
            if (result is Task task)
            {
                task.ContinueWith(_ => Report(invocation), TaskContinuationOptions.ExecuteSynchronously);
            }
            else
            {
                Report(invocation);
            }

            return result; // the task itself: the caller awaits it as before
        }

        private static void Report(IMethodInvocation invocation)
            => Console.WriteLine($"{invocation.Method.Name} is done");
    }
    #endregion
}

namespace Shop.Tests
{
    using AopAlliance.Aop;
    using NUnit.Framework;
    using Shop.Advice;
    using Spring.Aop.Framework;
    using Spring.Aop.Support;

    public class AdviceTests
    {
        [Test]
        public void Around()
        {
            var open = true;
            var payments = Advise(new ClosedShopInterceptor(() => open));

            Assert.That(payments.Pay(5), Is.EqualTo(5));
            open = false;
            Assert.That(ConsoleOutput.Of(() => Assert.That(payments.Pay(5), Is.Zero)), Is.Empty);
        }

        [Test]
        public void BeforeAfterAndThrows()
        {
            var payments = Advise(new AskedAdvice(), new PaidAdvice(), new FailedAdvice());

            Assert.That(ConsoleOutput.Of(() => payments.Pay(5)), Is.EqualTo(new[] { "asked for 5", "pay 5", "paid 5" }));
            Assert.That(ConsoleOutput.Of(() => Assert.That(() => payments.Pay(0), Throws.TypeOf<TimeoutException>())),
                Is.EqualTo(new[] { "asked for 0", "pay 0", "the bank is slow" }));
            Assert.That(ConsoleOutput.Of(() => Assert.That(() => payments.Pay(-1), Throws.ArgumentException)),
                Is.EqualTo(new[] { "asked for -1", "pay -1", "Pay failed: ArgumentException" }));
        }

        [Test]
        public void OneClassWithTwoTypes() =>
            Assert.That(ConsoleOutput.Of(() => Advise(new BothAdvice()).Pay(5)), Is.EqualTo(new[] { "before", "pay 5" }));

        [Test]
        public void ThrowsAdviceWithoutAHandlerFailsWithTheFirstCall()
        {
            var payments = Advise(new NoHandlerAdvice());

            Assert.That(() => payments.Pay(5), Throws.ArgumentException);
        }

        [Test]
        public void ReturnValueOfAnotherType()
        {
            Assert.That(() => Advise(new ReplaceInterceptor("5")).Pay(5), Throws.TypeOf<InvalidCastException>());
            Assert.That(() => Advise(new ReplaceInterceptor(null)).Pay(5), Throws.TypeOf<NullReferenceException>());
        }

        [Test]
        public void ChangedArgument()
        {
            var payments = Advise(new DoubleInterceptor());

            Assert.That(payments.Pay(5), Is.EqualTo(10));
        }

        [Test]
        public async Task Async()
        {
            var payments = Advise(new DoneInterceptor());
            var bankAnswer = new TaskCompletionSource<bool>();
            Task<decimal> paying = null;

            Assert.That(ConsoleOutput.Of(() => paying = payments.PayAsync(5, bankAnswer.Task)), Is.Empty);
            var output = ConsoleOutput.Of(() =>
            {
                bankAnswer.SetResult(true);
                paying.Wait();
            });

            Assert.That(output, Is.EqualTo(new[] { "pay 5", "PayAsync is done" }));
            Assert.That(await paying, Is.EqualTo(5));
            Assert.That(ConsoleOutput.Of(() => payments.Pay(5)), Is.EqualTo(new[] { "pay 5", "Pay is done" }));
        }

        [Test]
        public async Task AsyncWithTheSmallerInterfaces()
        {
            var payments = Advise(new AskedAdvice(), new Shop.Advice.Async.PaidAdvice(), new FailedAdvice());
            var bankAnswer = new TaskCompletionSource<bool>();
            Task<decimal> paying = null;

            Assert.That(ConsoleOutput.Of(() => paying = payments.PayAsync(5, bankAnswer.Task)), Is.EqualTo(new[] { "asked for 5" }));
            Assert.That(ConsoleOutput.Of(() =>
            {
                bankAnswer.SetResult(true);
                paying.Wait();
            }), Is.EqualTo(new[] { "pay 5", "paid 5" }));
            Assert.That(await paying, Is.EqualTo(5));

            Assert.That(ConsoleOutput.Of(() => payments.Pay(5)), Is.EqualTo(new[] { "asked for 5", "pay 5", "paid 5" }));
            Assert.That(ConsoleOutput.Of(() => Assert.That(() => payments.PayAsync(0, bankAnswer.Task), Throws.TypeOf<TimeoutException>())),
                Is.EqualTo(new[] { "asked for 0", "pay 0", "the bank is slow" }));
        }

        private static IPayments Advise(params IAdvice[] advice)
        {
            var factory = new ProxyFactory(new Payments());
            foreach (var one in advice)
            {
                factory.AddAdvisor(new DefaultPointcutAdvisor(one));
            }

            return (IPayments) factory.GetProxy();
        }

        private class DoubleInterceptor : AopAlliance.Intercept.IMethodInterceptor
        {
            public object Invoke(AopAlliance.Intercept.IMethodInvocation invocation)
            {
                invocation.Arguments[0] = (decimal) invocation.Arguments[0] * 2;
                return invocation.Proceed();
            }
        }

        private class ReplaceInterceptor(object result) : AopAlliance.Intercept.IMethodInterceptor
        {
            public object Invoke(AopAlliance.Intercept.IMethodInvocation invocation) => result;
        }
    }
}
