namespace Shop.Retries
{
    public interface IBank
    {
        string Pay();
        int Balance();
        Task<int> BalanceAsync();
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class BankCallAttribute : Attribute;

    // Throws as often as it is told to, and answers then.
    public class Bank(int failures, Func<Exception> failure) : IBank
    {
        public Bank() : this(2, () => new TimeoutException())
        {
        }

        public int Calls { get; private set; }

        [BankCall]
        public string Pay() => ++Calls <= failures ? throw failure() : $"paid by call {Calls}";

        [BankCall]
        public int Balance() => ++Calls <= failures ? throw failure() : Calls;

        public async Task<int> BalanceAsync()
        {
            await Task.Yield();
            return Balance();
        }
    }

    public class PaymentException(string message, Exception innerException) : Exception(message, innerException);
}

namespace Shop.Retries
{
    #region retry-and-exceptions-configuration
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aspects;
    using Spring.Context.Attributes;

    [Configuration]
    public class RetryConfiguration
    {
        [ObjectDef]
        public virtual IBank Bank() => new Bank();

        [ObjectDef]
        public virtual RetryAdvice Retry() => new()
        {
            RetryExpression = "on exception name TimeoutException retry 3x delay 100ms"
        };

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "Bank" },
            InterceptorNames = ["Retry"]
        };
    }
    #endregion
}

namespace Shop.Retries
{
    using Microsoft.Extensions.Logging;
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aspects;
    using Spring.Aspects.Exceptions;
    using Spring.Context.Attributes;

    [Configuration]
    public class TranslationConfiguration
    {
        [ObjectDef]
        public virtual IBank Bank() => new Bank(3, () => new TimeoutException());

        [ObjectDef]
        public virtual RetryAdvice Retry() => new()
        {
            RetryExpression = "on exception name TimeoutException retry 3x delay 1ms"
        };

        #region retry-and-exceptions-translation
        [ObjectDef]
        public virtual ExceptionHandlerAdvice BankErrors()
        {
            var advice = new ExceptionHandlerAdvice
            {
                ExceptionHandlers = new[]
                {
                    "on exception name TimeoutException log 'No answer in ' + #method.Name",
                    "on exception name TimeoutException wrap Shop.Retries.PaymentException 'The bank does not answer'"
                }
            };
            advice.ExceptionHandlerDictionary.Add("log", new LogExceptionHandler { LogName = "Shop.Bank", LogLevel = LogLevel.Error });
            return advice;
        }

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "Bank" },
            InterceptorNames = ["BankErrors", "Retry"] // from the outside to the inside
        };
        #endregion
    }
}

namespace Shop.Tests
{
    using AopAlliance.Aop;
    using Microsoft.Extensions.Logging;
    using NUnit.Framework;
    using Shop.Retries;
    using Spring.Aop.Framework;
    using Spring.Aspects;
    using Spring.Aspects.Exceptions;
    using Spring.Context.Attributes;
    using Spring.Context.Support;
    using Spring.Objects.Factory;

    public class RetryTests
    {
        [Configuration]
        public class BrokenRuleConfiguration
        {
            [ObjectDef]
            public virtual RetryAdvice Retry() => new() { RetryExpression = "on exception name TimeoutException retry 3x delay 1.5s" };
        }

        [Test]
        public void RetryInTheContainer()
        {
            using var context = AspectContainer.Start<RetryConfiguration>();
            Assert.That(context.GetObject<IBank>().Pay(), Is.EqualTo("paid by call 3"));

            using var xml = new XmlApplicationContext("file://~/Aspects/retry.xml");
            Assert.That(xml.GetObject<IBank>().Pay(), Is.EqualTo("paid by call 3"));
        }

        [TestCase("on exception name TimeoutException retry 3x delay 1ms", 3)]
        [TestCase("on exception name TimeoutException retry 3x rate (0.001 * #n)", 3)]
        [TestCase("on exception (#e is T(System.TimeoutException)) retry 3x delay 1ms", 3)]
        [TestCase("on exception (#e.Message == 'busy') retry 3x delay 1ms", 1)]
        [TestCase("on exception name Timeout retry 3x delay 1ms", 3, Description = "a part of the name")]
        [TestCase("on exception name IOException,TimeoutException retry 3x delay 1ms", 3)]
        [TestCase("on exception name IOException, TimeoutException retry 3x delay 1ms", 3, Description = "a space after the comma")]
        [TestCase("on exception name System.TimeoutException retry 3x delay 1ms", 1, Description = "with the namespace")]
        [TestCase("on exception name SystemException retry 3x delay 1ms", 1, Description = "a base class")]
        public void WhichExceptionsAndHowOften(string rule, int calls)
        {
            var bank = new Bank(int.MaxValue, () => new TimeoutException());

            Assert.That(() => WithRetry(bank, rule).Pay(), Throws.TypeOf<TimeoutException>());
            Assert.That(bank.Calls, Is.EqualTo(calls));
        }

        [TestCase("on exception name TimeoutException retry 3x")]
        [TestCase("on exception name TimeoutException retry 3x delay 1.5s")]
        public void MistakeInARetryRule(string rule) =>
            Assert.That(() => WithRetry(new Bank(), rule), Throws.ArgumentException);

        [Test]
        public void MistakeInARuleStopsTheContainer() =>
            Assert.That(() => AspectContainer.Start<BrokenRuleConfiguration>(), Throws.TypeOf<ObjectCreationException>().With.InnerException.TypeOf<ArgumentException>());

        [Test]
        public void ARuleWithoutAnAttemptIsRejected() =>
            Assert.That(() => WithRetry(new Bank(), "on exception name TimeoutException retry 0x delay 1ms"), Throws.ArgumentException);

        [Test]
        public void TranslateAfterTheLastAttempt()
        {
            var logs = new RecordingLoggerProvider();
            var before = Spring.LogManager.LoggerFactory;
            using var factory = LoggerFactory.Create(logging => logging.AddProvider(logs));
            Spring.LogManager.LoggerFactory = factory;
            try
            {
                using var context = AspectContainer.Start<TranslationConfiguration>();
                logs.Entries.Clear();

                Assert.That(() => context.GetObject<IBank>().Pay(),
                    Throws.TypeOf<PaymentException>().With.Message.EqualTo("The bank does not answer").And.InnerException.TypeOf<TimeoutException>());
                Assert.That(logs.Entries.Where(entry => entry.Level == LogLevel.Error).Select(entry => entry.Message), Is.EqualTo(new[] { "No answer in Pay" }));
                Assert.That(logs.Categories, Does.Contain("Shop.Bank"));
            }
            finally
            {
                Spring.LogManager.LoggerFactory = before;
            }
        }

        [Test]
        public void Actions()
        {
            Assert.That(() => WithRule("wrap System.InvalidOperationException").Pay(),
                Throws.InvalidOperationException.With.Message.EqualTo("Wrapped TimeoutException").And.InnerException.TypeOf<TimeoutException>());
            Assert.That(() => WithRule("replace System.InvalidOperationException 'closed'").Pay(),
                Throws.InvalidOperationException.With.Message.EqualTo("closed").And.InnerException.Null);
            Assert.That(() => WithRule("translate new Shop.Retries.PaymentException('In ' + #method.Name, #e)").Pay(),
                Throws.TypeOf<PaymentException>().With.Message.EqualTo("In Pay"));
            Assert.That(WithRule("return 'later'").Pay(), Is.EqualTo("later"));
            Assert.That(WithRule("return -1").Balance(), Is.EqualTo(-1));
            Assert.That(WithRule("swallow").Pay(), Is.Null);
            Assert.That(WithRule("swallow").Balance(), Is.Zero);
            Assert.That(WithRule("execute #e.ToString()").Pay(), Is.Null);
            Assert.That(WithRule("execute #e.ToString()").Balance(), Is.Zero);
            Assert.That(() => WithRule("log 'failed'").Pay(), Throws.TypeOf<TimeoutException>());
        }

        [Test]
        public async Task ActionsOnAnAsyncMethod()
        {
            Assert.That(await WithRule("return -1").BalanceAsync(), Is.EqualTo(-1));
            Assert.That(await WithRule("swallow").BalanceAsync(), Is.Zero);
            Assert.That(await WithRule("execute #e.ToString()").BalanceAsync(), Is.Zero);

            Task<int> translated = WithRule("wrap Shop.Retries.PaymentException 'no answer'").BalanceAsync();
            await Assert.ThatAsync(() => translated, Throws.TypeOf<PaymentException>().With.InnerException.TypeOf<TimeoutException>());
        }

        [TestCase("wrap Shop.Retries.PaymentExeption 'x'", Description = "a type that does not exist")]
        [TestCase("wrap PaymentException 'x'", Description = "a type without its namespace")]
        [TestCase("replace PaymentException 'x'")]
        [TestCase("replace Shop.Retries.PaymentException 'x'", Description = "no constructor with a string only")]
        [TestCase("wrap Shop.Retries.PaymentException 'doesn't'", Description = "a text with an apostrophe")]
        [TestCase("translate new PaymentException('x', #e)")]
        [TestCase("translate 'x'", Description = "no exception")]
        [TestCase("execute #e.NoSuchMethod()")]
        [TestCase("return #e.NoSuchProperty")]
        public void MistakeInAnActionLeavesTheException(string action)
        {
            Assert.That(() => WithRule(action).Pay(), Throws.TypeOf<TimeoutException>());
            Assert.That(() => WithRule(action).Balance(), Throws.TypeOf<TimeoutException>());
        }

        [Test]
        public void ApostrophesAndUnknownActions()
        {
            Assert.That(() => WithRule("wrap Shop.Retries.PaymentException 'doesn''t'").Pay(), Throws.TypeOf<PaymentException>().With.Message.EqualTo("doesn't"));
            Assert.That(() => WithRule("explode"), Throws.ArgumentException, "an unknown action is found at the start");
        }

        private static IBank WithRetry(IBank bank, string rule)
        {
            var retry = new RetryAdvice { RetryExpression = rule };
            retry.AfterPropertiesSet();
            return Advise(bank, retry);
        }

        private static IBank WithRule(string action)
        {
            var advice = new ExceptionHandlerAdvice { ExceptionHandlers = new[] { "on exception name TimeoutException " + action } };
            advice.AfterPropertiesSet();
            return Advise(new Bank(int.MaxValue, () => new TimeoutException()), advice);
        }

        private static IBank Advise(IBank bank, IAdvice advice)
        {
            var factory = new ProxyFactory(bank);
            factory.AddAdvice(advice);
            return (IBank) factory.GetProxy();
        }
    }
}
