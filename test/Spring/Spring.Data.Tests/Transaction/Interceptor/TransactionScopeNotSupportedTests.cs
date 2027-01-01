using System.Runtime.ExceptionServices;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Data.Core;
using Spring.Transaction.Support;
using Ambient = System.Transactions.Transaction;
using Resource = Spring.Transaction.Interceptor.TransactionScopeOnAsyncMethodTests.Resource;
using Scope = System.Transactions.TransactionScope;
using ScopeFlow = System.Transactions.TransactionScopeAsyncFlowOption;
using ScopeOption = System.Transactions.TransactionScopeOption;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// With a <see cref="TxScopeTransactionManager"/> a method with <see cref="TransactionPropagation.NotSupported"/> runs
/// outside the ambient transaction.
/// </summary>
[TestFixture]
public class TransactionScopeNotSupportedTests
{
    private const string Committed = "committed";
    private const string RolledBack = "rolled back";

    private TxScopeTransactionManager _manager;
    private IService _service;

    [SetUp]
    public void SetUp()
    {
        _manager = new TxScopeTransactionManager();
        _service = Advised(_manager);
    }

    public interface IService
    {
        Task Run(Func<Task> body);
        Task Outside(Func<Task> body);
    }

    public class Service : IService
    {
        [Transaction]
        public virtual Task Run(Func<Task> body) => body();

        [Transaction(TransactionPropagation.NotSupported)]
        public virtual Task Outside(Func<Task> body) => body();
    }

    [Test]
    public void TheMethodIsOutsideAndTheTransactionComesBack([Values] TransactionSynchronizationState synchronization)
    {
        _manager.TransactionSynchronization = synchronization;
        string ambient = null, inside = "not run", resumed = null;

        Template(TransactionPropagation.Required).Execute(_ =>
        {
            ambient = Identifier();
            Template(TransactionPropagation.NotSupported).Execute(_ =>
            {
                inside = Identifier();
                return null;
            });
            resumed = Identifier();
            return null;
        });

        Assert.That((inside, resumed), Is.EqualTo(((string) null, ambient)));
    }

    [Test]
    public void TheTransactionsInsideAreNotPartOfTheOneOutside()
    {
        Resource outer = new(), own = new();
        string supports = "not run";

        Assert.That(() => Template(TransactionPropagation.Required).Execute(_ =>
        {
            outer.Enlist();
            Template(TransactionPropagation.NotSupported).Execute(_ =>
            {
                Template(TransactionPropagation.Supports).Execute(_ =>
                {
                    supports = Identifier();
                    return null;
                });
                Assert.That(() => Template(TransactionPropagation.Mandatory).Execute(_ => null),
                    Throws.TypeOf<IllegalTransactionStateException>());
                return Template(TransactionPropagation.Required).Execute(_ =>
                {
                    own.Enlist();
                    return null;
                });
            });
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That((supports, outer.Outcome, own.Outcome), Is.EqualTo(((string) null, RolledBack, Committed)));
        Assert.That(own.Transaction, Is.Not.EqualTo(outer.Transaction));
    }

    [Test]
    public void AnExceptionOfTheMethodDoesNotMarkTheTransaction()
    {
        var outer = new Resource();

        Template(TransactionPropagation.Required).Execute(_ =>
        {
            outer.Enlist();
            Assert.That(() => Template(TransactionPropagation.NotSupported).Execute(_ => throw new InvalidOperationException()),
                Throws.InvalidOperationException);
            return null;
        });

        Assert.That(outer.Outcome, Is.EqualTo(Committed));
    }

    [Test]
    public void TheMethodIsOutsideAnAbortedTransactionToo()
    {
        string inside = "not run";

        Assert.That(() => Template(TransactionPropagation.Required).Execute(_ =>
        {
            Ambient.Current.Rollback();
            return Template(TransactionPropagation.NotSupported).Execute(_ =>
            {
                inside = Identifier();
                return null;
            });
        }), Throws.InstanceOf<UnexpectedRollbackException>());

        Assert.That(inside, Is.Null);
        Assert.That(Ambient.Current, Is.Null);
    }

    [Test]
    public void TheMethodIsOutsideAScopeOfTheApplication()
    {
        Resource application = new(), own = new();
        string inside = "not run";

        using (new Scope())
        {
            application.Enlist();
            string ambient = Identifier();
            Template(TransactionPropagation.NotSupported).Execute(_ =>
            {
                inside = Identifier();
                return Template(TransactionPropagation.Required).Execute(_ =>
                {
                    own.Enlist();
                    return null;
                });
            });
            Assert.That(Identifier(), Is.EqualTo(ambient));
        }

        Assert.That((inside, application.Outcome, own.Outcome), Is.EqualTo(((string) null, RolledBack, Committed)));
    }

    [Test]
    public void ANewTransactionStillLeavesTheOuterOneAmbientAfterItsCommit()
    {
        _manager.TransactionSynchronization = TransactionSynchronizationState.Always;
        string ambient = null, afterCommit = null;

        Template(TransactionPropagation.Required).Execute(_ =>
        {
            ambient = Identifier();
            return Template(TransactionPropagation.RequiresNew).Execute(_ =>
            {
                TransactionSynchronizationManager.RegisterSynchronization(new AfterCommitDo(() => afterCommit = Identifier()));
                return null;
            });
        });

        Assert.That(afterCommit, Is.EqualTo(ambient));
    }

    private sealed class AfterCommitDo(Action action) : TransactionSynchronizationAdapter
    {
        public override void AfterCommit() => action();
    }

    [Test]
    public async Task AnAsyncMethodIsOutsideUntilItsTaskHasEnded()
    {
        Resource outer = new(), own = new();
        var gate = Gate();
        var seen = new List<object>();

        Task task = _service.Run(async () =>
        {
            outer.Enlist();
            string ambient = Identifier();
            ITransactionStatus status = Status;

            Task outside = _service.Outside(async () =>
            {
                seen.Add(Identifier());
                await gate.Task;
                seen.Add(Identifier());
                seen.Add(Status.IsNewTransaction);
                await _service.Run(async () =>
                {
                    await Task.Yield();
                    own.Enlist();
                });
            });

            seen.Add(Identifier() == ambient && ReferenceEquals(Status, status));
            gate.SetResult(true);
            await outside;
            seen.Add(Identifier() == ambient && ReferenceEquals(Status, status));
            throw new InvalidOperationException("roll back");
        });

        await Assert.ThatAsync(() => task, Throws.InvalidOperationException);
        Assert.That(seen, Is.EqualTo(new object[] { null, true, null, false, true }));
        Assert.That((outer.Outcome, own.Outcome), Is.EqualTo((RolledBack, Committed)));
    }

    [Test]
    public async Task AnExceptionOfAnAsyncMethodIsInItsTaskAndDoesNotMarkTheTransaction()
    {
        var outer = new Resource();
        var exception = new InvalidOperationException();
        Exception failure = null;

        await _service.Run(async () =>
        {
            outer.Enlist();
            try
            {
                await _service.Outside(async () =>
                {
                    await Task.Yield();
                    throw exception;
                });
            }
            catch (InvalidOperationException e)
            {
                failure = e;
            }
        });

        Assert.That((failure, outer.Outcome), Is.EqualTo(((Exception) exception, Committed)));
    }

    [Test]
    public void AnAsyncMethodIsOutsideAScopeThatDoesNotFlow([Values] bool continuesOnTheCaller) => OnAThreadOfItsOwn(() =>
    {
        var gate = new TaskCompletionSource<bool>(continuesOnTheCaller
            ? TaskCreationOptions.None
            : TaskCreationOptions.RunContinuationsAsynchronously);
        string before = "not run", after = "not run";
        int caller = Environment.CurrentManagedThreadId, resumedOn = 0;

        using (new Scope())
        {
            string ambient = Identifier();
            Task task = _service.Outside(async () =>
            {
                before = Identifier();
                await gate.Task.ConfigureAwait(false);
                resumedOn = Environment.CurrentManagedThreadId;
                after = Identifier();
            });
            Assert.That(Identifier(), Is.EqualTo(ambient));

            gate.SetResult(true);
            task.GetAwaiter().GetResult();
            Assert.That(Identifier(), Is.EqualTo(ambient));
        }

        Assert.That(resumedOn == caller, Is.EqualTo(continuesOnTheCaller));
        Assert.That((before, after), Is.EqualTo(((string) null, (string) null)));
        Assert.That(Ambient.Current, Is.Null);
    });

    /// <summary>
    /// With synchronization the call is not waited for, and is not refused either. The suspension ends when the method
    /// returns its task.
    /// </summary>
    [Test]
    public void AnAsyncMethodThatIsNotWaitedForIsOutsideAfterAnAwaitToo()
    {
        _manager.TransactionSynchronization = TransactionSynchronizationState.Always;
        var gate = Gate();
        string before = "not run", after = "not run";

        Template(TransactionPropagation.Required).Execute(_ =>
        {
            string ambient = Identifier();
            Task task = _service.Outside(async () =>
            {
                before = Identifier();
                await gate.Task;
                after = Identifier();
            });
            Assert.That(Identifier(), Is.EqualTo(ambient));

            gate.SetResult(true);
            task.GetAwaiter().GetResult();
            return null;
        });

        Assert.That((before, after), Is.EqualTo(((string) null, (string) null)));
    }

    [Test]
    public void AnotherManagerDoesNotReadTheAmbientTransaction()
    {
        IService service = Advised(FakeItEasy.A.Fake<IPlatformTransactionManager>());

        using var scope = new Scope();
        scope.Complete();

        // Transaction.Current throws here until the scope is disposed.
        Assert.That(() => { _ = service.Outside(() => Task.CompletedTask); }, Throws.Nothing);
    }

    [Test]
    public void WithoutATransactionTheCallerGetsTheTaskOfTheMethod()
    {
        var gate = Gate();

        Task returned = _service.Outside(() => gate.Task);

        Assert.That((object) returned, Is.SameAs(gate.Task));
        gate.SetResult(true);
    }

    [Test]
    public async Task ExecuteAsyncIsOutsideUntilItsTaskHasEnded()
    {
        string after = "not run";
        bool resumed = false;

        await Template(TransactionPropagation.Required).ExecuteAsync(async _ =>
        {
            string ambient = Identifier();
            await Template(TransactionPropagation.NotSupported).ExecuteAsync(async _ =>
            {
                await Task.Yield();
                after = Identifier();
            });
            resumed = Identifier() == ambient;
        });

        Assert.That((after, resumed), Is.EqualTo(((string) null, true)));
    }

    /// <summary>
    /// What a NotSupported method relies on where it is not waited for: the code after an await, once the Suppress scope
    /// it began under has been disposed. It falls back to what is bound to its thread, which for a scope that doesn't
    /// flow is the transaction on the thread that opened it.
    /// </summary>
    [Test]
    public void WhatTheCodeAfterAnAwaitSeesOnceItsSuppressScopeIsDisposed()
    {
        var seen = new[]
        {
            "flowing, on the pool: " + See(ScopeFlow.Enabled, onTheCaller: false, ended: false),
            "flowing, on the caller: " + See(ScopeFlow.Enabled, onTheCaller: true, ended: false),
            "not flowing, on the pool: " + See(ScopeFlow.Suppress, onTheCaller: false, ended: false),
            "not flowing, on the caller: " + See(ScopeFlow.Suppress, onTheCaller: true, ended: false),
            "after the transaction: " + See(ScopeFlow.Enabled, onTheCaller: false, ended: true)
        };

        const string nothing = "none, a new scope has its own, then none";
        Assert.That(seen, Is.EqualTo(new[]
        {
            "flowing, on the pool: " + nothing,
            "flowing, on the caller: " + nothing,
            "not flowing, on the pool: " + nothing,
            "not flowing, on the caller: the outer, a new scope has the outer, then the outer",
            "after the transaction: " + nothing
        }));
    }

    private static string See(ScopeFlow flow, bool onTheCaller, bool ended)
    {
        string seen = null;
        OnAThreadOfItsOwn(() =>
        {
            var gate = new TaskCompletionSource<bool>(onTheCaller
                ? TaskCreationOptions.None
                : TaskCreationOptions.RunContinuationsAsynchronously);
            Task<(string, int)> after;

            using (new Scope(ScopeOption.Required, flow))
            {
                string outer = Identifier();
                using (new Scope(ScopeOption.Suppress, ScopeFlow.Enabled))
                {
                    after = See(gate.Task, outer);
                }

                if (!ended)
                {
                    gate.SetResult(true);
                    after.Wait();
                }
            }

            gate.TrySetResult(true);
            (seen, int resumedOn) = after.GetAwaiter().GetResult();
            Assert.That(resumedOn == Environment.CurrentManagedThreadId, Is.EqualTo(onTheCaller));
        });
        return seen;
    }

    private static async Task<(string, int)> See(Task gate, string outer)
    {
        await gate.ConfigureAwait(false);

        int thread = Environment.CurrentManagedThreadId;
        string Name() => Identifier() is not { } current ? "none" : current == outer ? "the outer" : "its own";

        try
        {
            string seen = Name();
            using (var inner = new Scope(ScopeOption.Required, ScopeFlow.Enabled))
            {
                seen += ", a new scope has " + Name();
                inner.Complete();
            }

            return (seen + ", then " + Name(), thread);
        }
        catch (Exception e)
        {
            return (e.ToString(), thread);
        }
    }

    /// <summary>
    /// NUnit gives the test thread a <see cref="SynchronizationContext"/>, and .NET doesn't continue after an await on the
    /// thread that completes the task while that has one.
    /// </summary>
    private static void OnAThreadOfItsOwn(Action test)
    {
        ExceptionDispatchInfo failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static string Identifier() => Ambient.Current?.TransactionInformation.LocalIdentifier;

    private static ITransactionStatus Status => TransactionAspectSupport.CurrentTransactionStatus;

    private static TaskCompletionSource<bool> Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private TransactionTemplate Template(TransactionPropagation propagation) => new(_manager) { PropagationBehavior = propagation };

    private static IService Advised(IPlatformTransactionManager manager)
    {
        var factory = new ProxyFactory(new Service());
        factory.AddAdvice(new TransactionInterceptor
        {
            TransactionManager = manager,
            TransactionAttributeSource = new AttributesTransactionAttributeSource()
        });
        return (IService) factory.GetProxy();
    }
}
