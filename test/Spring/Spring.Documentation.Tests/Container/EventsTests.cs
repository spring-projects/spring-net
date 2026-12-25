using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Events;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;

namespace Shop.Events
{
    #region events-publish
    public class OrderPlaced(int number) : ApplicationEventArgs
    {
        public int Number => number;
    }

    public class OrderService(IApplicationEventPublisher events)
    {
        public void Place(int number)
        {
            // ... save the order ...
            events.PublishEvent(this, new OrderPlaced(number));
        }
    }
    #endregion

    #region events-listener
    public class Warehouse : IApplicationEventListener
    {
        public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
        {
            if (e is OrderPlaced placed)
            {
                Console.WriteLine($"Packing order {placed.Number}");
            }
        }
    }
    #endregion

    #region events-code
    [Configuration]
    public class OrderConfiguration
    {
        // The container itself.
        [Autowired]
        public IApplicationEventPublisher Events { get; set; }

        [ObjectDef]
        public virtual OrderService OrderService() => new OrderService(Events);

        [ObjectDef]
        public virtual Warehouse Warehouse() => new Warehouse();
    }
    #endregion

    public class Failing : IApplicationEventListener
    {
        public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
        {
            if (e is OrderPlaced)
            {
                throw new InvalidOperationException("no paper");
            }
        }
    }

    [Configuration]
    public class FailingConfiguration : OrderConfiguration
    {
        [ObjectDef]
        public virtual Failing Failing() => new();
    }

    public class ContextLog : IApplicationEventListener, IApplicationContextAware
    {
        public IApplicationContext ApplicationContext { get; set; }

        public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
        {
            Console.WriteLine(e.GetType().Name);
            if (e is ContextClosedEventArgs)
            {
                Assert.That(() => ApplicationContext.GetObject("anything"), Throws.InvalidOperationException);
            }
        }
    }

    [Configuration]
    public class ContextLogConfiguration
    {
        [ObjectDef]
        public virtual ContextLog ContextLog() => new();
    }

    public class FailingAtTheEnd : IApplicationEventListener, IDisposable
    {
        public bool Disposed { get; private set; }

        public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
        {
            if (e is ContextClosedEventArgs)
            {
                throw new InvalidOperationException("too late");
            }
        }

        public void Dispose() => Disposed = true;
    }

    [Configuration]
    public class FailingAtTheEndConfiguration
    {
        [ObjectDef]
        public virtual FailingAtTheEnd FailingAtTheEnd() => new();
    }

    public class PaymentArgs(decimal amount) : EventArgs
    {
        public decimal Amount => amount;
    }

    #region events-registry-classes
    public class Payments
    {
        public event EventHandler<PaymentArgs> Received;

        public void Receive(decimal amount) => Received?.Invoke(this, new PaymentArgs(amount));
    }

    public class Bookkeeping
    {
        public void Book(object sender, PaymentArgs e) => Console.WriteLine($"Booked {e.Amount}");
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.Events;

    public class EventsTests
    {
        [Test]
        public void Code()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = Start(typeof(OrderConfiguration));
                context.GetObject<OrderService>().Place(7);
            });

            Assert.That(output, Is.EqualTo(new[] { "Packing order 7" }));
        }

        [Test]
        public void Xml()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = new XmlApplicationContext("file://~/Container/events.xml");
                context.GetObject<OrderService>().Place(7);
            });

            Assert.That(output, Is.EqualTo(new[] { "Packing order 7" }));
        }

        [Test]
        public void AFailingListenerFailsThePublisherAfterAllHaveRun()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = Start(typeof(FailingConfiguration));
                Assert.That(() => context.GetObject<OrderService>().Place(7), Throws.TypeOf<ApplicationContextException>());
            });

            Assert.That(output, Is.EqualTo(new[] { "Packing order 7" }));
        }

        [Test]
        public void EventsOfTheContainer()
        {
            var output = ConsoleOutput.Of(() => Start(typeof(ContextLogConfiguration)).Dispose());

            Assert.That(output, Is.EqualTo(new[] { nameof(ContextRefreshedEventArgs), nameof(ContextClosedEventArgs) }));
        }

        [Test]
        public void AFailingListenerAtTheEndDoesNotStopTheDisposal()
        {
            var context = Start(typeof(FailingAtTheEndConfiguration));
            var listener = context.GetObject<FailingAtTheEnd>();

            Assert.That(context.Dispose, Throws.Nothing);
            Assert.That(listener.Disposed, Is.True);
        }

        // The child finds the listeners of its parent, and publishes to the parent as well.
        [Test]
        public void AListenerOfTheParentHearsAnEventOfTheChildTwice()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var parent = new XmlApplicationContext("file://~/Container/events.xml");
                using var child = new GenericApplicationContext(parent);
                child.Refresh();
                child.PublishEvent(this, new OrderPlaced(8));
            });

            Assert.That(output, Is.EqualTo(new[] { "Packing order 8", "Packing order 8" }));
        }

        [Test]
        public void Registry()
        {
            using var context = new GenericApplicationContext();
            context.Refresh();
            var payments = new Payments();
            var bookkeeping = new Bookkeeping();

            var output = ConsoleOutput.Of(() =>
            {
                #region events-registry
                context.PublishEvents(payments);
                context.Subscribe(bookkeeping, typeof(Payments));
                #endregion
                payments.Receive(5);
                context.Unsubscribe(bookkeeping, typeof(Payments));
                payments.Receive(6);
            });

            Assert.That(output, Is.EqualTo(new[] { "Booked 5" }));
        }

        [Test]
        public void ListenerInXml()
        {
            var output = ConsoleOutput.Of(() =>
            {
                using var context = new XmlApplicationContext("file://~/Container/events-listener.xml");
                context.GetObject<Payments>().Receive(5);
            });

            Assert.That(output, Is.EqualTo(new[] { "Booked 5" }));
        }

        private static CodeConfigApplicationContext Start(Type configuration)
        {
            var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == configuration);
            context.Refresh();
            return context;
        }
    }
}
