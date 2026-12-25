using System.Reflection;
using AopAlliance.Intercept;
using FakeItEasy;
using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// A transaction ends when the method returns. A method that returns a task or an async stream still works then,
/// so it can't have one.
/// </summary>
[TestFixture]
public class TransactionOnAsyncMethodTests
{
    private IPlatformTransactionManager _transactionManager;

    [SetUp]
    public void SetUp()
    {
        _transactionManager = A.Fake<IPlatformTransactionManager>();
    }

    public interface IAsyncService
    {
        Task SaveTask();
        Task<int> SaveTaskOfInt();
        ValueTask SaveValueTask();
        ValueTask<int> SaveValueTaskOfInt();
        IAsyncEnumerable<int> SaveStream();
        Task SaveLater(Task work);
    }

    [Transaction]
    public class AsyncService : IAsyncService
    {
        public int Calls { get; private set; }

        public Task SaveTask()
        {
            Calls++;
            return Task.CompletedTask;
        }

        public Task<int> SaveTaskOfInt()
        {
            Calls++;
            return Task.FromResult(1);
        }

        public ValueTask SaveValueTask()
        {
            Calls++;
            return default;
        }

        public ValueTask<int> SaveValueTaskOfInt()
        {
            Calls++;
            return new ValueTask<int>(1);
        }

        public IAsyncEnumerable<int> SaveStream()
        {
            Calls++;
            return Numbers();
        }

        public async Task SaveLater(Task work)
        {
            Calls++;
            await work;
        }

        private static async IAsyncEnumerable<int> Numbers()
        {
            await Task.Yield();
            yield return 1;
        }
    }

    [TestCase(nameof(IAsyncService.SaveTask))]
    [TestCase(nameof(IAsyncService.SaveTaskOfInt))]
    [TestCase(nameof(IAsyncService.SaveValueTask))]
    [TestCase(nameof(IAsyncService.SaveValueTaskOfInt))]
    [TestCase(nameof(IAsyncService.SaveStream))]
    public void RefusedBeforeTheTransactionAndTheMethodBegin(string method)
    {
        var target = new AsyncService();
        var service = Advised<IAsyncService>(target);

        Assert.That(() => Call(service, method), Throws.TypeOf<TransactionUsageException>());
        // The answer for the type is cached now.
        Assert.That(() => Call(service, method), Throws.TypeOf<TransactionUsageException>());

        AssertTransactions(begun: 0, committed: 0);
        Assert.That(target.Calls, Is.Zero);
    }

    [Test]
    public void RefusedWhileTheWorkIsStillRunning()
    {
        var target = new AsyncService();
        var service = Advised<IAsyncService>(target);

        // Thrown by the call, not stored in a task that nobody may await.
        Assert.That(() => { _ = service.SaveLater(new TaskCompletionSource<bool>().Task); }, Throws.TypeOf<TransactionUsageException>());

        AssertTransactions(begun: 0, committed: 0);
        Assert.That(target.Calls, Is.Zero);
    }

    [Test]
    public void TheMessageNamesTheClassTheMethodAndTheWaysOut()
    {
        var service = Advised<IAsyncService>(new AsyncService());

        var message = Assert.Throws<TransactionUsageException>(() => service.SaveTask()).Message;

        Assert.That(message, Does.Contain(typeof(AsyncService).FullName + ".SaveTask"));
        Assert.That(message, Does.Contain("synchronous"));
        Assert.That(message, Does.Contain("System.Transactions.TransactionScope"));
        Assert.That(message, Does.Contain("https://springframework.net/docs/4.x/aspects/async/"));
    }

    [Test]
    public void TheMessageNamesTheClassBehindAnotherProxy()
    {
        var inner = new ProxyFactory(new AsyncService()).GetProxy();
        var service = Advised<IAsyncService>(inner);

        Assert.That(() => service.SaveTask(),
            Throws.TypeOf<TransactionUsageException>().With.Message.Contains(typeof(AsyncService).FullName + ".SaveTask"));
    }

    public interface IMixedService
    {
        int Save();
        void SaveNothing();
        object SaveObject();
        IEnumerable<int> SaveMany();
        Task SaveAsync();
    }

    [Transaction]
    public class MixedService : IMixedService
    {
        public virtual int Save() => 1;

        public virtual void SaveNothing()
        {
        }

        public virtual object SaveObject() => "saved";

        public virtual IEnumerable<int> SaveMany() => [1, 2];

        public virtual Task SaveAsync() => Task.CompletedTask;
    }

    [Test]
    public void OnlyTheAsyncMethodsOfATransactionalClassAreRefusedBehindAnInterfaceProxy()
    {
        var service = Advised<IMixedService>(new MixedService());

        Assert.That(service, Is.Not.InstanceOf<MixedService>());
        CheckMixedService(service.Save, service.SaveNothing, service.SaveObject, service.SaveMany, service.SaveAsync);
    }

    [Test]
    public void OnlyTheAsyncMethodsOfATransactionalClassAreRefusedBehindAClassProxy()
    {
        var service = Advised<MixedService>(new MixedService(), proxyTargetType: true);

        CheckMixedService(service.Save, service.SaveNothing, service.SaveObject, service.SaveMany, service.SaveAsync);
    }

    private void CheckMixedService(Func<int> save, Action saveNothing, Func<object> saveObject, Func<IEnumerable<int>> saveMany, Func<Task> saveAsync)
    {
        Assert.That(save(), Is.EqualTo(1));
        saveNothing();
        Assert.That(saveObject(), Is.EqualTo("saved"));
        Assert.That(saveMany(), Is.EqualTo(new[] { 1, 2 }));
        AssertTransactions(begun: 4, committed: 4);

        Assert.That(() => { _ = saveAsync(); },
            Throws.TypeOf<TransactionUsageException>().With.Message.Contains(typeof(MixedService).FullName + ".SaveAsync"));
        AssertTransactions(begun: 4, committed: 4);
    }

    public interface IGenericService<T>
    {
        T Save(T value);
        TResult Run<TResult>(Func<TResult> work);
    }

    [Transaction]
    public class GenericService<T> : IGenericService<T>
    {
        public T Save(T value) => value;

        public TResult Run<TResult>(Func<TResult> work) => work();
    }

    [Test]
    public void ATypeParameterThatIsATaskIsRefused()
    {
        var numbers = Advised<IGenericService<int>>(new GenericService<int>());
        Assert.That(numbers.Save(1), Is.EqualTo(1));
        Assert.That(numbers.Run(() => 2), Is.EqualTo(2));
        AssertTransactions(begun: 2, committed: 2);

        var tasks = Advised<IGenericService<Task>>(new GenericService<Task>());
        Assert.That(() => { _ = tasks.Save(Task.CompletedTask); }, Throws.TypeOf<TransactionUsageException>());
        Assert.That(() => { _ = numbers.Run(() => Task.FromResult(2)); }, Throws.TypeOf<TransactionUsageException>());
        AssertTransactions(begun: 2, committed: 2);
    }

    public interface IAsyncServiceWithoutTransaction
    {
        Task<int> Never();
        Task<int> NotSupported();
    }

    [Transaction]
    public class AsyncServiceWithoutTransaction : IAsyncServiceWithoutTransaction
    {
        [Transaction(TransactionPropagation.Never)]
        public Task<int> Never() => Task.FromResult(1);

        [Transaction(TransactionPropagation.NotSupported)]
        public Task<int> NotSupported() => Task.FromResult(2);
    }

    public class AsyncServiceWithoutAttribute : IAsyncServiceWithoutTransaction
    {
        public Task<int> Never() => Task.FromResult(3);

        public Task<int> NotSupported() => Task.FromResult(4);
    }

    [Test]
    public async Task AsyncMethodsThatRunWithoutATransactionStayAllowed()
    {
        var service = Advised<IAsyncServiceWithoutTransaction>(new AsyncServiceWithoutTransaction());

        Assert.That(await service.Never(), Is.EqualTo(1));
        Assert.That(await service.NotSupported(), Is.EqualTo(2));
    }

    [Test]
    public async Task AsyncMethodsWithoutAnAttributeStayAllowed()
    {
        var service = Advised<IAsyncServiceWithoutTransaction>(new AsyncServiceWithoutAttribute());

        Assert.That(await service.Never(), Is.EqualTo(3));
        AssertTransactions(begun: 0, committed: 0);
    }

    [TestCase(TransactionPropagation.Required)]
    [TestCase(TransactionPropagation.RequiresNew)]
    [TestCase(TransactionPropagation.Supports)]
    [TestCase(TransactionPropagation.Mandatory)]
    [TestCase(TransactionPropagation.Nested)]
    public void EveryPropagationThatCanHaveATransactionIsRefused(TransactionPropagation propagation)
    {
        var source = new MatchAlwaysTransactionAttributeSource { TransactionAttribute = new DefaultTransactionAttribute(propagation) };
        var service = Advised<IAsyncService>(new AsyncService(), source);

        Assert.That(() => service.SaveTask(), Throws.TypeOf<TransactionUsageException>());
        AssertTransactions(begun: 0, committed: 0);
    }

    [Test]
    public void TransactionProxyFactoryObjectRefusesThemToo()
    {
        var factory = new TransactionProxyFactoryObject
        {
            PlatformTransactionManager = _transactionManager,
            TransactionAttributeSource = new NameMatchTransactionAttributeSource { NameProperties = new() { ["Save*"] = "PROPAGATION_REQUIRED" } },
            Target = new MixedService()
        };
        factory.AfterPropertiesSet();
        var service = (IMixedService) factory.GetObject();

        Assert.That(service.Save(), Is.EqualTo(1));
        Assert.That(() => service.SaveAsync(), Throws.TypeOf<TransactionUsageException>());
        AssertTransactions(begun: 1, committed: 1);
    }

    /// <summary>An aspect of an application may know how to wait for a task, so the base class doesn't refuse one.</summary>
    public class OwnTransactionAspect : TransactionAspectSupport, IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation)
        {
            var info = CreateTransactionIfNecessary(invocation.Method, invocation.This.GetType());
            var result = invocation.Proceed();
            CleanupTransactionInfo(info);
            CommitTransactionAfterReturning(info);
            return result;
        }
    }

    [Test]
    public async Task AnAspectOfTheApplicationDecidesForItself()
    {
        var factory = new ProxyFactory(new AsyncService());
        factory.AddAdvice(new OwnTransactionAspect
        {
            TransactionManager = _transactionManager,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });

        Assert.That(await ((IAsyncService) factory.GetProxy()).SaveTaskOfInt(), Is.EqualTo(1));
        AssertTransactions(begun: 1, committed: 1);
    }

    private T Advised<T>(object target, ITransactionAttributeSource source = null, bool proxyTargetType = false)
    {
        var factory = new ProxyFactory(target) { ProxyTargetType = proxyTargetType };
        factory.AddAdvice(new TransactionInterceptor
        {
            TransactionManager = _transactionManager,
            TransactionAttributeSource = source ?? new AttributesTransactionAttributeSource()
        });
        return (T) factory.GetProxy();
    }

    private static void Call(IAsyncService service, string method)
    {
        try
        {
            typeof(IAsyncService).GetMethod(method).Invoke(service, null);
        }
        catch (TargetInvocationException ex)
        {
            throw ex.InnerException;
        }
    }

    private void AssertTransactions(int begun, int committed)
    {
        A.CallTo(() => _transactionManager.GetTransaction(A<ITransactionDefinition>._)).MustHaveHappened(begun, Times.Exactly);
        A.CallTo(() => _transactionManager.Commit(A<ITransactionStatus>._)).MustHaveHappened(committed, Times.Exactly);
        A.CallTo(() => _transactionManager.Rollback(A<ITransactionStatus>._)).MustNotHaveHappened();
    }
}
