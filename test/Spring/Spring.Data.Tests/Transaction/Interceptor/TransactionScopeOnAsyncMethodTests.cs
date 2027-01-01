using System.Data;
using FakeItEasy;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Data.Support;
using Spring.Objects.Factory.Support;
using Spring.Transaction.Support;
using Ambient = System.Transactions.Transaction;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// With a <see cref="TxScopeTransactionManager"/> an async method has its transaction until its work has ended. The tests
/// enlist resources in the ambient transaction, so they need no database.
/// </summary>
[TestFixture]
public class TransactionScopeOnAsyncMethodTests
{
    private const string Committed = "committed";
    private const string RolledBack = "rolled back";

    private IService _service;

    [SetUp]
    public void SetUp()
    {
        _service = Advised(new TxScopeTransactionManager());
    }

    public interface IService
    {
        Task Run(Func<Task> body);
        Task<int> Count(Func<Task> body);
        ValueTask RunValue(Func<Task> body);
        ValueTask<int> CountValue(Func<Task> body);
        Task RequiresNew(Func<Task> body);
        Task Mandatory(Func<Task> body);
        Task Tolerating(Func<Task> body);
        Task Short(Func<Task> body);
        Task NoFlow(Func<Task> body);
        IAsyncEnumerable<int> Stream();
        void Synchronously(Action body);
    }

    [Transaction]
    public class Service : IService
    {
        public virtual Task Run(Func<Task> body) => body();

        public virtual async Task<int> Count(Func<Task> body)
        {
            await body();
            return 1;
        }

        public virtual async ValueTask RunValue(Func<Task> body) => await body();

        public virtual async ValueTask<int> CountValue(Func<Task> body)
        {
            await body();
            return 1;
        }

        [Transaction(TransactionPropagation.RequiresNew)]
        public virtual Task RequiresNew(Func<Task> body) => body();

        [Transaction(TransactionPropagation.Mandatory)]
        public virtual Task Mandatory(Func<Task> body) => body();

        [Transaction(NoRollbackFor = new[] { typeof(ArgumentException) })]
        public virtual Task Tolerating(Func<Task> body) => body();

        [Transaction(Timeout = 1)]
        public virtual Task Short(Func<Task> body) => body();

        [Transaction(AsyncFlowOption = System.Transactions.TransactionScopeAsyncFlowOption.Suppress)]
        public virtual Task NoFlow(Func<Task> body) => body();

        public virtual IAsyncEnumerable<int> Stream() => null;

        public virtual void Synchronously(Action body) => body();
    }

    [TestCase(nameof(IService.Run))]
    [TestCase(nameof(IService.Count))]
    [TestCase(nameof(IService.RunValue))]
    [TestCase(nameof(IService.CountValue))]
    public async Task TheTransactionEndsWhenTheWorkHasEnded(string method)
    {
        Resource before = new(), after = new();
        var gate = Gate();

        Task task = Call(_service, method, async () =>
        {
            before.Enlist();
            await gate.Task;
            after.Enlist();
        });

        // the caller has its own again, while the work still runs
        AssertNoTransactionHere();
        Assert.That((task.IsCompleted, before.Outcome), Is.EqualTo((false, (string) null)));

        gate.SetResult(true);
        await task;

        Assert.That((before.Outcome, after.Outcome), Is.EqualTo((Committed, Committed)));
        Assert.That(after.Transaction, Is.EqualTo(before.Transaction));
        if (task is Task<int> counted)
        {
            Assert.That(await counted, Is.EqualTo(1));
        }

        AssertNoTransactionHere();
    }

    [Test]
    public async Task AnExceptionAfterAnAwaitRollsBack()
    {
        var resource = new Resource();
        var exception = new InvalidOperationException();

        Task task = _service.Run(async () =>
        {
            await Task.Yield();
            resource.Enlist();
            throw exception;
        });

        Assert.That(await Failure(task), Is.SameAs(exception));
        Assert.That(resource.Outcome, Is.EqualTo(RolledBack));
    }

    [Test]
    public async Task ACancellationRollsBack()
    {
        var resource = new Resource();

        Task task = _service.Run(async () =>
        {
            resource.Enlist();
            await Task.Yield();
            throw new OperationCanceledException();
        });

        Assert.That(await Failure(task), Is.InstanceOf<OperationCanceledException>());
        Assert.That((task.IsCanceled, resource.Outcome), Is.EqualTo((true, RolledBack)));
    }

    [Test]
    public async Task ARuleCanCommitInSpiteOfAnException()
    {
        var resource = new Resource();
        var exception = new ArgumentException();

        Task task = _service.Tolerating(async () =>
        {
            await Task.Yield();
            resource.Enlist();
            throw exception;
        });

        Assert.That(await Failure(task), Is.SameAs(exception));
        Assert.That(resource.Outcome, Is.EqualTo(Committed));
    }

    [Test]
    public void ACompletedTaskCommitsAtOnce()
    {
        var resource = new Resource();

        Task task = _service.Run(() =>
        {
            resource.Enlist();
            return Task.CompletedTask;
        });

        Assert.That((task.IsCompleted, resource.Outcome), Is.EqualTo((true, Committed)));
        AssertNoTransactionHere();
    }

    [Test]
    public void AMethodThatThrowsBeforeItReturnsATaskThrowsAtTheCall()
    {
        var resource = new Resource();

        Assert.That(() =>
        {
            _ = _service.Run(() =>
            {
                resource.Enlist();
                throw new InvalidOperationException("before the task");
            });
        }, Throws.InvalidOperationException.With.Message.EqualTo("before the task"));

        Assert.That(resource.Outcome, Is.EqualTo(RolledBack));
        AssertNoTransactionHere();
    }

    [Test]
    public async Task AFailureToBeginIsInTheTask()
    {
        Task task = _service.Mandatory(() => Task.CompletedTask);

        Assert.That(await Failure(task), Is.InstanceOf<IllegalTransactionStateException>());
        AssertNoTransactionHere();
    }

    [Test]
    public async Task AFailureToCommitIsInTheTask()
    {
        var resource = new Resource { RefusesToCommit = true };

        Task task = _service.Run(async () =>
        {
            await Task.Yield();
            resource.Enlist();
        });

        Assert.That(await Failure(task), Is.InstanceOf<UnexpectedRollbackException>());
        AssertNoTransactionHere();
    }

    [Test]
    public async Task RequiredInsideIsPartOfTheTransaction([Values] bool fail)
    {
        Resource outer = new(), inner = new();

        Task task = _service.Run(async () =>
        {
            await Task.Yield();
            outer.Enlist();
            await _service.Run(async () =>
            {
                await Task.Yield();
                inner.Enlist();
            });
            Assert.That(inner.Outcome, Is.Null);
            if (fail)
            {
                throw new InvalidOperationException();
            }
        });

        if (fail)
        {
            await Failure(task);
        }
        else
        {
            await task;
        }

        string expected = fail ? RolledBack : Committed;
        Assert.That((outer.Outcome, inner.Outcome), Is.EqualTo((expected, expected)));
        Assert.That(inner.Transaction, Is.EqualTo(outer.Transaction));
    }

    [Test]
    public async Task RequiresNewInsideCommitsOnItsOwn()
    {
        Resource outer = new(), inner = new();

        Task task = _service.Run(async () =>
        {
            outer.Enlist();
            await Task.Yield();
            await _service.RequiresNew(async () =>
            {
                await Task.Yield();
                inner.Enlist();
            });
            Assert.That((outer.Outcome, inner.Outcome), Is.EqualTo(((string) null, Committed)));
            throw new InvalidOperationException();
        });

        await Failure(task);
        Assert.That((outer.Outcome, inner.Outcome), Is.EqualTo((RolledBack, Committed)));
        Assert.That(inner.Transaction, Is.Not.EqualTo(outer.Transaction));
    }

    [Test]
    public async Task CallsInParallelInsideATransaction()
    {
        Resource outer = new(), joined1 = new(), joined2 = new(), own1 = new(), own2 = new();
        var gate = Gate();

        Func<Task> Enlisting(Resource resource, bool fail = false) => async () =>
        {
            await gate.Task;
            resource.Enlist();
            if (fail)
            {
                throw new InvalidOperationException();
            }
        };

        await _service.Run(async () =>
        {
            outer.Enlist();
            Task first = _service.Run(Enlisting(joined1));
            Task second = _service.Run(Enlisting(joined2));
            Task third = _service.RequiresNew(Enlisting(own1));
            Task fourth = _service.RequiresNew(Enlisting(own2, fail: true));
            gate.SetResult(true);

            await Task.WhenAll(first, second, third);
            await Failure(fourth);
            Assert.That(Ambient.Current.TransactionInformation.LocalIdentifier, Is.EqualTo(outer.Transaction));
        });

        Assert.That(new[] { outer.Outcome, joined1.Outcome, joined2.Outcome, own1.Outcome, own2.Outcome },
            Is.EqualTo(new[] { Committed, Committed, Committed, Committed, RolledBack }));
        Assert.That(new[] { joined1.Transaction, joined2.Transaction }, Is.All.EqualTo(outer.Transaction));
        Assert.That(new[] { outer.Transaction, own1.Transaction, own2.Transaction }, Is.Unique);
    }

    /// <summary>Its part of the transaction is not complete, so nothing of the transaction may be committed.</summary>
    [Test]
    public async Task AJoinedCallThatStillRunsRollsTheTransactionBack()
    {
        var outer = new Resource();
        var gate = Gate();
        Task later = null;

        Task task = _service.Run(() =>
        {
            outer.Enlist();
            later = _service.Run(() => gate.Task);
            return Task.CompletedTask;
        });

        Assert.That(await Failure(task), Is.InstanceOf<UnexpectedRollbackException>());
        Assert.That(outer.Outcome, Is.EqualTo(RolledBack));
        gate.SetResult(true);
        await later;
    }

    [Test]
    public async Task AnAsyncMethodInsideASynchronousTransaction()
    {
        Resource outer = new(), joined = new(), own = new();
        var gate = Gate();
        Task later = null;

        _service.Synchronously(() =>
        {
            outer.Enlist();
            ITransactionStatus status = Status;
            Ambient ambient = Ambient.Current;

            _service.Run(async () =>
            {
                await Task.Delay(20).ConfigureAwait(false);
                joined.Enlist();
            }).GetAwaiter().GetResult();
            later = _service.RequiresNew(async () =>
            {
                await gate.Task;
                own.Enlist();
            });

            Assert.That(Status, Is.SameAs(status));
            Assert.That(Ambient.Current, Is.EqualTo(ambient));
        });

        Assert.That((outer.Outcome, joined.Outcome), Is.EqualTo((Committed, Committed)));
        AssertNoTransactionHere();

        gate.SetResult(true);
        await later;
        Assert.That(own.Outcome, Is.EqualTo(Committed));
        Assert.That(own.Transaction, Is.Not.EqualTo(outer.Transaction));
    }

    [Test]
    public void AMethodCalledInAScopeThatDoesNotFlowStaysInItsTransaction([Values] bool complete)
    {
        var resource = new Resource();

        // the default of TransactionScope: the ambient transaction stays on this thread
        using (var scope = new System.Transactions.TransactionScope())
        {
            _service.Run(async () =>
            {
                await Task.Delay(20).ConfigureAwait(false);
                resource.Enlist();
            }).GetAwaiter().GetResult();
            Assert.That(resource.Outcome, Is.Null);
            if (complete)
            {
                scope.Complete();
            }
        }

        Assert.That(resource.Outcome, Is.EqualTo(complete ? Committed : RolledBack));
        AssertNoTransactionHere();
    }

    [Test]
    public void AMethodThatJoinsAnAbortedTransactionDoesNotWorkOutsideIt()
    {
        bool outside = false;

        using (new System.Transactions.TransactionScope())
        {
            Ambient.Current.Rollback();
            Assert.That(() => _service.Run(async () =>
            {
                await Task.Delay(20).ConfigureAwait(false);
                outside = Ambient.Current == null;
            }).GetAwaiter().GetResult(), Throws.InstanceOf<UnexpectedRollbackException>());
        }

        Assert.That(outside, Is.False);
        AssertNoTransactionHere();
    }

    [Test]
    public async Task TheCurrentStatusIsThatOfTheCallInTheWholeMethod()
    {
        await _service.Run(async () =>
        {
            ITransactionStatus status = Status;
            Assert.That(status.IsNewTransaction, Is.True);
            await Task.Yield();
            Assert.That(Status, Is.SameAs(status));

            _service.Synchronously(() =>
            {
                Assert.That(Status, Is.Not.SameAs(status));
                Assert.That(Status.IsNewTransaction, Is.False);
            });
            Assert.That(Status, Is.SameAs(status));

            await _service.RequiresNew(async () =>
            {
                ITransactionStatus inner = Status;
                Assert.That(inner, Is.Not.SameAs(status));
                await Task.Yield();
                Assert.That(Status, Is.SameAs(inner));
            });
            Assert.That(Status, Is.SameAs(status));
        });

        AssertNoTransactionHere();
    }

    [Test]
    public async Task WorkThatIsNotAwaitedHasNoStatusAfterTheTransaction()
    {
        var gate = Gate();
        Task<Exception> later = null;

        await _service.Run(() =>
        {
            later = Task.Run(async () =>
            {
                await gate.Task;
                try
                {
                    _ = Status;
                    return null;
                }
                catch (Exception e)
                {
                    return e;
                }
            });
            return Task.CompletedTask;
        });
        gate.SetResult(true);

        Assert.That(await later, Is.TypeOf<NoTransactionException>());
    }

    [Test]
    public async Task RollbackOnlySetAfterAnAwaitRollsBack()
    {
        var resource = new Resource();

        await _service.Run(async () =>
        {
            resource.Enlist();
            await Task.Yield();
            Status.SetRollbackOnly();
        });

        Assert.That(resource.Outcome, Is.EqualTo(RolledBack));
    }

    [Test]
    public async Task RollbackOnlySetByACallThatJoinedIsReportedToTheCaller()
    {
        var resource = new Resource();

        Task task = _service.Run(async () =>
        {
            resource.Enlist();
            await _service.Run(async () =>
            {
                await Task.Yield();
                Status.SetRollbackOnly();
            });
        });

        Assert.That(await Failure(task), Is.InstanceOf<UnexpectedRollbackException>());
        Assert.That(resource.Outcome, Is.EqualTo(RolledBack));
    }

    [Test]
    public async Task ATimeoutRollsBack()
    {
        var resource = new Resource();

        Task task = _service.Short(async () =>
        {
            var ended = Gate();
            Ambient.Current.TransactionCompleted += (_, _) => ended.TrySetResult(true);
            resource.Enlist();
            await Task.WhenAny(ended.Task, Task.Delay(TimeSpan.FromSeconds(30)));
        });

        Assert.That(await Failure(task), Is.InstanceOf<UnexpectedRollbackException>());
        Assert.That(resource.Outcome, Is.EqualTo(RolledBack));
    }

    [Test]
    public void TheThreadThatEndsTheWorkHasNoTransactionAfterwards()
    {
        var gate = new TaskCompletionSource<bool>(); // continues inside SetResult
        Task task = _service.Run(async () => await gate.Task.ConfigureAwait(false));
        bool ended = false;
        Exception failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                gate.SetResult(true);
                ended = task.IsCompleted;
                AssertNoTransactionHere();
            }
            catch (Exception e)
            {
                failure = e;
            }
        });
        thread.Start();
        thread.Join();

        Assert.That((ended, failure), Is.EqualTo((true, (Exception) null)));
    }

    [Test]
    public async Task AManagerDerivedFromTxScopeTransactionManagerCanFollowToo()
    {
        var resource = new Resource();

        await Advised(new DerivedManager()).Run(async () =>
        {
            await Task.Yield();
            resource.Enlist();
        });

        Assert.That(resource.Outcome, Is.EqualTo(Committed));
    }

    private sealed class DerivedManager : TxScopeTransactionManager;

    [Test]
    public async Task TransactionProxyFactoryObjectDoesTheSame()
    {
        var factory = new TransactionProxyFactoryObject
        {
            PlatformTransactionManager = new TxScopeTransactionManager(),
            TransactionAttributeSource = new AttributesTransactionAttributeSource(),
            Target = new Service()
        };
        factory.AfterPropertiesSet();

        await CommitsAfterTheWork((IService) factory.GetObject());
    }

    [Test]
    public async Task AnInheritanceProxyDoesTheSame()
    {
        DefaultListableObjectFactory factory = new();
        factory.RegisterSingleton("transaction", Interceptor(new TxScopeTransactionManager()));
        factory.RegisterObjectDefinition("service", new RootObjectDefinition(typeof(Service)));
        InheritanceBasedAopConfigurer configurer = new()
        {
            ObjectNames = new[] { "service" },
            InterceptorNames = ["transaction"],
            ObjectFactory = factory
        };
        configurer.PostProcessObjectFactory(factory);

        await CommitsAfterTheWork((IService) factory.GetObject("service"));
    }

    private static async Task CommitsAfterTheWork(IService service)
    {
        var resource = new Resource();
        var gate = Gate();

        Task task = service.Run(async () =>
        {
            await gate.Task;
            resource.Enlist();
        });
        gate.SetResult(true);
        await task;

        Assert.That(resource.Outcome, Is.EqualTo(Committed));
        AssertNoTransactionHere();
    }

    [Test]
    public void AsyncFlowOptionSuppressIsRefused()
    {
        AssertRefused(body => _service.NoFlow(body), "AsyncFlowOption");
    }

    [TestCase(TransactionSynchronizationState.Always)]
    [TestCase(TransactionSynchronizationState.OnActualTransaction)]
    public void AManagerWithTransactionSynchronizationIsRefused(TransactionSynchronizationState synchronization)
    {
        IService service = Advised(new TxScopeTransactionManager { TransactionSynchronization = synchronization });

        AssertRefused(body => service.Run(body), "TransactionSynchronization");
    }

    [Test]
    public void ActiveSynchronizationsOnTheThreadAreRefused()
    {
        TransactionSynchronizationManager.InitSynchronization();
        try
        {
            AssertRefused(body => _service.Run(body), "bound to this thread");
        }
        finally
        {
            TransactionSynchronizationManager.ClearSynchronization();
        }
    }

    /// <summary>Its connection is bound to the thread, and the work after an await would not use it.</summary>
    [Test]
    public void ATransactionOfAnAdoPlatformTransactionManagerAroundIsRefused()
    {
        var connection = A.Fake<IDbConnection>();
        var provider = A.Fake<IDbProvider>();
        A.CallTo(() => provider.CreateConnection()).Returns(connection);

        new TransactionTemplate(new AdoPlatformTransactionManager(provider)).Execute(_ =>
        {
            AssertRefused(body => _service.Run(body), "bound to this thread");
            return null;
        });
    }

    /// <summary>As Hibernate without a DbProvider, NMS and MSMQ do, which bind no ADO.NET connection.</summary>
    [Test]
    public void ATransactionThatBindsNoAdoConnectionIsRefusedToo()
    {
        var key = new object();
        TransactionSynchronizationManager.BindResource(key, new OtherHolder { SynchronizedWithTransaction = true });
        try
        {
            AssertRefused(body => _service.Run(body), "bound to this thread");
        }
        finally
        {
            TransactionSynchronizationManager.UnbindResource(key);
        }
    }

    private sealed class OtherHolder : ResourceHolderSupport;

    /// <summary>All transactions of the manager share the adapter, and the default one holds a single scope.</summary>
    [Test]
    public void AManagerWithItsOwnTransactionScopeAdapterIsRefused()
    {
        IService service = Advised(new TxScopeTransactionManager(new DefaultTransactionScopeAdapter()));

        AssertRefused(body => service.Run(body), nameof(ITransactionScopeAdapter));
    }

    [Test]
    public void AnAsyncStreamIsRefused()
    {
        Assert.That(() => _service.Stream(), Throws.TypeOf<TransactionUsageException>().With.Message.Contains("Task<T>"));
        AssertNoTransactionHere();
    }

    [Test]
    public void TheRefusalOfAnotherManagerNamesTheOneThatCan()
    {
        IService service = Advised(A.Fake<IPlatformTransactionManager>());

        AssertRefused(body => service.Run(body), nameof(TxScopeTransactionManager));
    }

    private static void AssertRefused(Func<Func<Task>, Task> call, string message)
    {
        bool ran = false;

        Assert.That(() =>
        {
            _ = call(() =>
            {
                ran = true;
                return Task.CompletedTask;
            });
        }, Throws.TypeOf<TransactionUsageException>()
            .With.Message.Contains(message)
            .And.Message.Contains(typeof(Service).FullName)
            .And.Message.Contains("https://springframework.net/docs/4.x/aspects/async/"));

        Assert.That(ran, Is.False);
        Assert.That(Ambient.Current, Is.Null);
        Assert.That(() => Status, Throws.TypeOf<NoTransactionException>());
    }

    private static ITransactionStatus Status => TransactionAspectSupport.CurrentTransactionStatus;

    private static void AssertNoTransactionHere()
    {
        Assert.That(Ambient.Current, Is.Null);
        Assert.That(TransactionSynchronizationManager.SynchronizationActive, Is.False);
        Assert.That(() => Status, Throws.TypeOf<NoTransactionException>());
    }

    private static TaskCompletionSource<bool> Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static async Task<Exception> Failure(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception e)
        {
            return e;
        }

        Assert.Fail("The task has succeeded.");
        return null;
    }

    private static Task Call(IService service, string method, Func<Task> body)
    {
        return method switch
        {
            nameof(IService.Run) => service.Run(body),
            nameof(IService.Count) => service.Count(body),
            nameof(IService.RunValue) => service.RunValue(body).AsTask(),
            _ => service.CountValue(body).AsTask()
        };
    }

    private static TransactionInterceptor Interceptor(IPlatformTransactionManager manager)
    {
        return new TransactionInterceptor
        {
            TransactionManager = manager,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        };
    }

    private static IService Advised(IPlatformTransactionManager manager)
    {
        var factory = new ProxyFactory(new Service());
        factory.AddAdvice(Interceptor(manager));
        return (IService) factory.GetProxy();
    }

    /// <summary>A resource that takes part in the ambient transaction, and records how that ends.</summary>
    internal sealed class Resource : System.Transactions.IEnlistmentNotification
    {
        public bool RefusesToCommit { get; set; }

        /// <summary>The transaction it has enlisted in.</summary>
        public string Transaction { get; private set; }

        /// <summary>Null while the transaction has not ended.</summary>
        public string Outcome { get; private set; }

        public void Enlist()
        {
            Assert.That(Ambient.Current, Is.Not.Null, "there is no ambient transaction");
            Transaction = Ambient.Current.TransactionInformation.LocalIdentifier;
            Ambient.Current.EnlistVolatile(this, System.Transactions.EnlistmentOptions.None);
        }

        public void Prepare(System.Transactions.PreparingEnlistment preparingEnlistment)
        {
            if (RefusesToCommit)
            {
                Outcome = RolledBack;
                preparingEnlistment.ForceRollback();
            }
            else
            {
                preparingEnlistment.Prepared();
            }
        }

        public void Commit(System.Transactions.Enlistment enlistment)
        {
            Outcome = Committed;
            enlistment.Done();
        }

        public void Rollback(System.Transactions.Enlistment enlistment)
        {
            Outcome = RolledBack;
            enlistment.Done();
        }

        public void InDoubt(System.Transactions.Enlistment enlistment) => enlistment.Done();
    }
}
