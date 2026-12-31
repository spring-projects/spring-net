namespace Shop.Pooling
{
    public interface IPrinter
    {
        int Print();
        Task<int> PrintAsync(Task paper);
    }

    // Slow to create, and not safe to use from two threads.
    public class Printer : IPrinter, IDisposable
    {
        public static int Created;
        public static int Disposed;
        private readonly int _number = Interlocked.Increment(ref Created);

        public int Print() => _number;

        public async Task<int> PrintAsync(Task paper)
        {
            await paper;
            return _number;
        }

        public void Dispose() => Interlocked.Increment(ref Disposed);
    }

    // Holds its caller until the test lets it go.
    public class BusyInterceptor : AopAlliance.Intercept.IMethodInterceptor
    {
        public static ManualResetEventSlim Paper { get; } = new(true);

        public object Invoke(AopAlliance.Intercept.IMethodInvocation invocation)
        {
            Paper.Wait();
            return invocation.Proceed();
        }
    }
}

namespace Shop.Pooling
{
    #region pooling-configuration
    using Spring.Aop.Framework;
    using Spring.Aop.Target;
    using Spring.Context.Attributes;
    using Spring.Objects.Factory.Support;

    [Configuration]
    public class PrinterConfiguration
    {
        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual Printer OnePrinter() => new();

        [ObjectDef]
        public virtual SimplePoolTargetSource PrinterPool() => new()
        {
            TargetObjectName = "OnePrinter",
            MaxSize = 2
        };

        [ObjectDef]
        public virtual ProxyFactoryObject Printers() => new() { TargetSource = PrinterPool() };
    }
    #endregion

    [Configuration]
    public class BusyPrinterConfiguration : PrinterConfiguration
    {
        [ObjectDef]
        public virtual BusyInterceptor Busy() => new();

        [ObjectDef]
        public virtual ProxyFactoryObject BusyPrinters() => new() { TargetSource = PrinterPool(), InterceptorNames = ["Busy"] };
    }

    [Configuration]
    public class NoSizeConfiguration
    {
        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual Printer OnePrinter() => new();

        [ObjectDef]
        public virtual SimplePoolTargetSource PrinterPool() => new() { TargetObjectName = "OnePrinter" };
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.Pooling;
    using Spring.Aop.Target;
    using Spring.Objects.Factory;

    public class PoolingTests
    {
        [Test]
        public void Pool()
        {
            Printer.Created = Printer.Disposed = 0;
            using (var context = AspectContainer.Start<PrinterConfiguration>())
            {
                Assert.That(Printer.Created, Is.EqualTo(2), "all are created at the start");

                #region pooling-program
                var printers = context.GetObject<IPrinter>("Printers");
                printers.Print(); // takes a printer, prints, and gives it back
                #endregion

                Assert.That(context.GetObject<SimplePoolTargetSource>().Free, Is.EqualTo(2));
            }

            Assert.That(Printer.Disposed, Is.EqualTo(2));
        }

        [Test]
        public void AnotherCallerWaits()
        {
            using var context = AspectContainer.Start<BusyPrinterConfiguration>();
            var printers = context.GetObject<IPrinter>("BusyPrinters");
            var pool = context.GetObject<SimplePoolTargetSource>();
            BusyInterceptor.Paper.Reset();
            var calls = Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(() => printers.Print(), TaskCreationOptions.LongRunning)).ToArray();
            try
            {
                Assert.That(() => pool.Active, Is.EqualTo(2).After(10_000, 20));
                Assert.That(Task.WaitAny(calls, 100), Is.EqualTo(-1));
            }
            finally
            {
                BusyInterceptor.Paper.Set();
            }

            Assert.That(Task.WaitAll(calls, 10_000), Is.True);
        }

        [Test]
        public async Task AsyncMethodKeepsItsObjectUntilItEnds()
        {
            using var context = AspectContainer.Start<PrinterConfiguration>();
            var printers = context.GetObject<IPrinter>("Printers");
            var pool = context.GetObject<SimplePoolTargetSource>();
            var paper = new TaskCompletionSource<bool>();

            var first = printers.PrintAsync(paper.Task);
            var second = printers.PrintAsync(paper.Task);
            Assert.That(pool.Free, Is.Zero, "while both still print");
            paper.SetResult(true);

            Assert.That(await first, Is.Not.EqualTo(await second), "two printers");
            Assert.That(pool.Free, Is.EqualTo(2));
        }

        [Test]
        public void SizeIsRequired() =>
            Assert.That(() => AspectContainer.Start<NoSizeConfiguration>(), Throws.TypeOf<ObjectCreationException>());
    }
}
