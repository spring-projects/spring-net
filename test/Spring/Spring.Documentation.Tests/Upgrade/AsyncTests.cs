using System.Data;
using System.Transactions;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Aspects;
using Spring.Aspects.Cache;
using Spring.Caching;
using Spring.Context.Support;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Async
{
    public interface IPayments
    {
        Task Save(Task bankAnswer);
    }

    #region async-transaction
    public class Payments(AdoTemplate ado) : IPayments
    {
        [Transaction]
        public async Task Save(Task bankAnswer) // throws a TransactionUsageException
        {
            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
            await bankAnswer;
        }
    }
    #endregion

    public interface IReceipts
    {
        void Send(Task mailSent);
    }

    public class Receipts(AdoTemplate ado) : IReceipts
    {
        public Task Sent { get; private set; }

        [Transaction]
        public async void Send(Task mailSent)
        {
            var sent = new TaskCompletionSource<bool>();
            Sent = sent.Task;
            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
            await mailSent;
            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (2)");
            sent.SetResult(true);
        }
    }

    public interface IPaymentStore
    {
        void Save();
    }

    #region async-outside
    public class PaymentStore(AdoTemplate ado) : IPaymentStore
    {
        [Transaction]
        public void Save()
        {
            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (2)");
        }
    }

    public class PaymentService(IPaymentStore store)
    {
        public async Task Pay(Task bankAnswer)
        {
            await bankAnswer; // no transaction is open while this waits
            store.Save();     // all or nothing
        }
    }
    #endregion

    public class PaymentScope(AdoTemplate ado)
    {
        #region async-scope
        public async Task Save(Task bankAnswer)
        {
            using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

            ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
            await bankAnswer;

            scope.Complete(); // not reached when the bank refuses, and the insert is undone
        }
        #endregion
    }

    public interface ISupplier
    {
        Task Order();
    }

    public interface IRemoteCatalog
    {
        Task<string> Find(int id);
        Task Change(int id, Task saved);
    }

    public class RemoteCatalog : IRemoteCatalog
    {
        public int Calls { get; private set; }

        [CacheResult("cache", "#id")]
        public async Task<string> Find(int id)
        {
            Calls++;
            await Task.Yield();
            return Calls > 1 ? "pen" : throw new TimeoutException();
        }

        [InvalidateCache("cache", Keys = "#id")]
        public async Task Change(int id, Task saved) => await saved;
    }

    public class UnreliableSupplier(int failures, Func<Exception> failure) : ISupplier
    {
        public int Calls { get; private set; }

        public async Task Order()
        {
            Calls++;
            await Task.Yield();
            if (Calls <= failures)
            {
                throw failure();
            }
        }
    }
}

namespace Shop.Tests
{
    using Shop.Async;

    // What the aspects do with async methods today. A change of the libraries that makes one of these fail is good news:
    // update docs/_content/docs/4.x/aspects/async.md with it.
    public class AsyncTests
    {
        [TearDown]
        public void ResetStorage()
        {
            Spring.Threading.ThreadStaticStorage.UseAsyncLocal = false;
#if NETFRAMEWORK
            Spring.Threading.LogicalThreadContext.SetStorage(new Spring.Threading.CallContextStorage());
#endif
        }

        // "Ambient state" in what-differs.md
        [Test]
        public void WhatBecomesOfAValueThatAnAsyncMethodSets()
        {
            const string name = "shop.async";
            SetInAsyncMethod(name).GetAwaiter().GetResult();
            object value = Spring.Threading.LogicalThreadContext.GetData(name);
            Spring.Threading.LogicalThreadContext.FreeNamedDataSlot(name);

#if NETFRAMEWORK
            Assert.That(value, Is.Null);
#else
            Assert.That(value, Is.EqualTo("Ada"));
#endif
        }

        private static async Task SetInAsyncMethod(string name)
        {
            Spring.Threading.LogicalThreadContext.SetData(name, "Ada");
            await Task.CompletedTask;
        }

        [Test]
        public void TransactionOnAnAsyncMethodIsRefused()
        {
            var ado = CreateTable();
            var payments = (IPayments) InTransactions(new Payments(ado), ado);

            Assert.That(() => { _ = payments.Save(Task.CompletedTask); }, Throws.TypeOf<TransactionUsageException>());
            Assert.That(CountPayments(ado), Is.Zero, "the method did not run");
        }

        [Test]
        public async Task AsyncVoidIsNotRecognized()
        {
            var ado = CreateTable();
            var target = new Receipts(ado);
            var mailSent = new TaskCompletionSource<bool>();

            ((IReceipts) InTransactions(target, ado)).Send(mailSent.Task);

            Assert.That(CountPayments(ado), Is.EqualTo(1), "committed while the method still runs");
            mailSent.SetResult(true);
            await target.Sent;
            Assert.That(CountPayments(ado), Is.EqualTo(2), "outside the transaction");
        }

        [Test]
        public async Task WaitOutsideTheTransaction()
        {
            var ado = CreateTable();
            var service = new PaymentService((IPaymentStore) InTransactions(new PaymentStore(ado), ado));

            await service.Pay(Task.Delay(1));

            Assert.That(CountPayments(ado), Is.EqualTo(2));
            Assert.That(async () => await service.Pay(Task.FromException(new TimeoutException())), Throws.TypeOf<TimeoutException>());
            Assert.That(CountPayments(ado), Is.EqualTo(2));

            // The second insert fails, and takes the first one with it.
            ado.ExecuteNonQuery(CommandType.Text, "delete from payment; insert into payment values (2); create unique index once on payment(id)");
            Assert.That(async () => await service.Pay(Task.CompletedTask), Throws.Exception);
            Assert.That(CountPayments(ado), Is.EqualTo(1));
        }

        [Test]
        public async Task TransactionScopeAroundAnAwait()
        {
            var ado = CreateTable();
            var payments = new PaymentScope(ado);

            Assert.That(async () => await payments.Save(RefuseLater()), Throws.TypeOf<TimeoutException>());
            Assert.That(CountPayments(ado), Is.Zero);

            await payments.Save(Task.Delay(1));
            Assert.That(CountPayments(ado), Is.EqualTo(1));

            static async Task RefuseLater()
            {
                await Task.Delay(1);
                throw new TimeoutException();
            }
        }

        private static AdoTemplate CreateTable()
        {
            var provider = DbProviderFactory.GetDbProvider("SQLite");
            provider.ConnectionString = "Data Source=async.db";
            var ado = new AdoTemplate(provider);
            ado.ExecuteNonQuery(CommandType.Text, "drop table if exists payment; create table payment(id integer)");
            return ado;
        }

        private static object InTransactions(object target, AdoTemplate ado)
        {
            var factory = new ProxyFactory(target);
            factory.AddAdvice(new TransactionInterceptor
            {
                TransactionManager = new AdoPlatformTransactionManager(ado.DbProvider),
                TransactionAttributeSource = new AttributesTransactionAttributeSource()
            });
            return factory.GetProxy();
        }

        private static long CountPayments(AdoTemplate ado) => (long) ado.ExecuteScalar(CommandType.Text, "select count(*) from payment");

        [Test]
        public async Task RetryWaitsForTheWork()
        {
            var supplier = new UnreliableSupplier(2, () => new TimeoutException());
            await WithRetry(supplier, "on exception name TimeoutException retry 3x delay 1ms").Order();
            Assert.That(supplier.Calls, Is.EqualTo(3));

            supplier = new UnreliableSupplier(3, () => new TimeoutException());
            Task failed = WithRetry(supplier, "on exception name TimeoutException retry 3x delay 1ms").Order();
            await Assert.ThatAsync(() => failed, Throws.TypeOf<TimeoutException>());
            Assert.That(supplier.Calls, Is.EqualTo(3));
        }

        [TestCase(typeof(OperationCanceledException))]
        [TestCase(typeof(TaskCanceledException))]
        public async Task CancellationCountsAsAnException(Type type)
        {
            Func<Exception> cancel = () => (Exception) Activator.CreateInstance(type);

            await WithRetry(new UnreliableSupplier(1, cancel), "on exception name Canceled retry 3x delay 1ms").Order();

            Task cancelled = WithRetry(new UnreliableSupplier(1, cancel), "on exception name TimeoutException retry 3x delay 1ms").Order();
            await Task.WhenAny(cancelled);
            Assert.That(cancelled.IsCanceled, Is.True);
        }

        private static ISupplier WithRetry(ISupplier supplier, string rule)
        {
            var retry = new RetryAdvice { RetryExpression = rule };
            retry.AfterPropertiesSet();
            var factory = new ProxyFactory(supplier);
            factory.AddAdvice(retry);
            return (ISupplier) factory.GetProxy();
        }

        [Test]
        public async Task CacheKeepsTheResultOfWorkThatHasSucceeded()
        {
            var catalog = new RemoteCatalog();
            var cache = new NonExpiringCache();
            var cached = WithCache(catalog, cache);

            await Assert.ThatAsync(() => cached.Find(1), Throws.TypeOf<TimeoutException>());
            Assert.That(cache.Get(1), Is.Null);

            Assert.That(await cached.Find(1), Is.EqualTo("pen"));
            Assert.That(cache.Get(1), Is.EqualTo("pen"));

            Assert.That(await cached.Find(1), Is.EqualTo("pen"));
            Assert.That(catalog.Calls, Is.EqualTo(2));
        }

        [Test]
        public async Task CacheEntryIsRemovedWhenTheWorkHasSucceeded()
        {
            var cache = new NonExpiringCache();
            cache.Insert(1, "pen");
            var cached = WithCache(new RemoteCatalog(), cache);

            Assert.That(async () => await cached.Change(1, Task.FromException(new TimeoutException())), Throws.TypeOf<TimeoutException>());
            Assert.That(cache.Get(1), Is.EqualTo("pen"));

            var saved = new TaskCompletionSource<bool>();
            Task changing = cached.Change(1, saved.Task);
            Assert.That(cache.Get(1), Is.EqualTo("pen"));

            saved.SetResult(true);
            await changing;
            Assert.That(cache.Get(1), Is.Null);
        }

        private static IRemoteCatalog WithCache(IRemoteCatalog catalog, ICache cache)
        {
            var context = new StaticApplicationContext();
            context.ObjectFactory.RegisterSingleton("cache", cache);
            var factory = new ProxyFactory(catalog);
            factory.AddAdvisors(new CacheAspect { ApplicationContext = context });
            return (IRemoteCatalog) factory.GetProxy();
        }

        [TestCase(false, null)]
        [TestCase(true, "Ada")]
        public async Task AmbientStateAfterAnAwait(bool useAsyncLocal, string expected)
        {
#if NETFRAMEWORK
            if (useAsyncLocal)
            {
                Spring.Threading.LogicalThreadContext.SetStorage(new Spring.Threading.ThreadStaticStorage());
            }
#endif
            Spring.Threading.ThreadStaticStorage.UseAsyncLocal = useAsyncLocal;

            Spring.Threading.LogicalThreadContext.SetData("user", "Ada");
            var afterwards = await OnAnotherThread(() => Spring.Threading.LogicalThreadContext.GetData("user"));

            Assert.That(afterwards, Is.EqualTo(expected));
        }

        private static Task<object> OnAnotherThread(Func<object> read) =>
            Task.Factory.StartNew(read, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}
