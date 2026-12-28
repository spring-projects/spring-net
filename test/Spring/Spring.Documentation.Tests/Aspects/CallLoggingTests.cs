namespace Shop.CallLogging
{
    public interface IOrders
    {
        decimal Total(int id, string currency);
        Task<decimal> TotalAsync(int id, Task answer);
    }

    public class Orders : IOrders
    {
        public decimal Total(int id, string currency) => id == 0 ? throw new ArgumentException("no such order") : 12.5m;

        public async Task<decimal> TotalAsync(int id, Task answer)
        {
            await answer;
            return 12.5m;
        }
    }
}

namespace Shop.CallLogging
{
    #region logging-and-validation-log
    using Microsoft.Extensions.Logging;
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aspects.Logging;
    using Spring.Context.Attributes;

    [Configuration]
    public class CallLoggingConfiguration
    {
        [ObjectDef]
        public virtual IOrders Orders() => new Orders();

        [ObjectDef]
        public virtual SimpleLoggingAdvice CallLog() => new(useDynamicLogger: true)
        {
            LogLevel = LogLevel.Debug,
            LogMethodArguments = true,
            LogReturnValue = true,
            LogExecutionTime = true
        };

        [ObjectDef]
        public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
        {
            ObjectNames = new[] { "Orders" },
            InterceptorNames = ["CallLog"]
        };
    }
    #endregion
}

namespace Shop.CallValidation
{
    using Spring.Validation;

    public class Order
    {
        public decimal Amount { get; set; }
    }

    public interface IOrders
    {
        void Place(Order order);
        Task PlaceAsync(Order order);
    }

    public class Orders : IOrders
    {
        #region logging-and-validation-attribute
        public void Place([Validated("OrderValidator")] Order order)
        #endregion
        {
            Console.WriteLine("placed");
        }

        public async Task PlaceAsync([Validated("OrderValidator")] Order order) => await Task.Yield();
    }
}

namespace Shop.CallValidation
{
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aspects.Validation;
    using Spring.Context.Attributes;
    using Spring.Validation;
    using Spring.Validation.Actions;

    [Configuration]
    public class CallValidationConfiguration
    {
        [ObjectDef]
        public virtual IOrders Orders() => new Orders();

        #region logging-and-validation-validator
        [ObjectDef]
        public virtual IValidator OrderValidator() => new ConditionValidator("Amount > 0", null)
        {
            Actions = [new ErrorMessageAction("order.amount", "order")]
        };

        [ObjectDef]
        public virtual ParameterValidationAdvisor ArgumentValidation() => new();

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
        #endregion
    }

    [Configuration]
    public class SilentValidationConfiguration
    {
        [ObjectDef]
        public virtual IOrders Orders() => new Orders();

        [ObjectDef]
        public virtual IValidator OrderValidator() => new ConditionValidator("Amount > 0", null);

        [ObjectDef]
        public virtual ParameterValidationAdvisor ArgumentValidation() => new();

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }
}

namespace Shop.Tests
{
    using Microsoft.Extensions.Logging;
    using NUnit.Framework;
    using Shop.CallLogging;
    using Spring.Validation;

    public class CallLoggingTests
    {
        [Test]
        [SetCulture("en-US")]
        public void Calls()
        {
            var logs = new RecordingLoggerProvider();
            var before = Spring.LogManager.LoggerFactory;
            using var factory = LoggerFactory.Create(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(logs));
            Spring.LogManager.LoggerFactory = factory;
            try
            {
                using var context = AspectContainer.Start<CallLoggingConfiguration>();
                var orders = context.GetObject<IOrders>();
                logs.Entries.Clear();

                orders.Total(7, "EUR");
                Assert.That(logs.Categories, Does.Contain("Shop.CallLogging.Orders"));
                Assert.That(logs.Entries[0], Is.EqualTo((LogLevel.Debug, "Entering Total, id=7; currency=EUR")));
                Assert.That(logs.Entries[1].Message, Does.Match(@"^Exiting Total, return=12\.5, [\d.]+ ms$"));

                logs.Entries.Clear();
                Assert.That(() => orders.Total(0, "EUR"), Throws.ArgumentException);
                Assert.That(logs.Entries[1].Message, Does.StartWith("Exception thrown in Total"));

                logs.Entries.Clear();
                var answer = new TaskCompletionSource<bool>();
                var total = orders.TotalAsync(7, answer.Task);
                Assert.That(logs.Entries, Has.Count.EqualTo(1), "only the entry, while the work goes on");
                answer.SetResult(true);
                Assert.That(total.Result, Is.EqualTo(12.5m));
                Assert.That(logs.Entries[1].Message, Does.Match(@"^Exiting TotalAsync, return=12\.5, [\d.]+ ms$"));
            }
            finally
            {
                Spring.LogManager.LoggerFactory = before;
            }
        }
    }

    public class CallValidationTests
    {
        [Test]
        public void Arguments()
        {
            using var context = AspectContainer.Start<Shop.CallValidation.CallValidationConfiguration>();
            var orders = context.GetObject<Shop.CallValidation.IOrders>();

            Assert.That(ConsoleOutput.Of(() => orders.Place(new Shop.CallValidation.Order { Amount = 5 })), Is.EqualTo(new[] { "placed" }));

            var error = Assert.Throws<ValidationException>(() => orders.Place(new Shop.CallValidation.Order()));
            Assert.That(error.ValidationErrors.GetErrors("order").Single().Id, Is.EqualTo("order.amount"));

            Assert.That(() => { orders.PlaceAsync(new Shop.CallValidation.Order()); }, Throws.TypeOf<ValidationException>(), "thrown by the call, not by the task");
            Assert.That(() => orders.Place(null), Throws.TypeOf<Spring.Core.NullValueInNestedPathException>());
        }

        // The advice looks at the messages, not at the result of the validator.
        [Test]
        public void ValidatorWithoutAMessageStopsNothing()
        {
            using var context = AspectContainer.Start<Shop.CallValidation.SilentValidationConfiguration>();

            Assert.That(ConsoleOutput.Of(() => context.GetObject<Shop.CallValidation.IOrders>().Place(new Shop.CallValidation.Order())), Is.EqualTo(new[] { "placed" }));
        }
    }
}
