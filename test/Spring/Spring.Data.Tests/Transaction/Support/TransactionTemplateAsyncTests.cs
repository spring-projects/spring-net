using NUnit.Framework;
using Spring.Data.Core;
using Ambient = System.Transactions.Transaction;
using Outcome = System.Transactions.TransactionStatus;

namespace Spring.Transaction.Support;

[TestFixture]
public class TransactionTemplateAsyncTests
{
    private TransactionTemplate _template;

    [SetUp]
    public void SetUp()
    {
        _template = new TransactionTemplate(new TxScopeTransactionManager());
    }

    [Test]
    public async Task TheResultComesAfterTheCommit()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Outcome? outcome = null;

        Task<int> task = _template.ExecuteAsync(async _ =>
        {
            Ambient.Current.TransactionCompleted += (_, e) => outcome = e.Transaction.TransactionInformation.Status;
            await gate.Task;
            return 42;
        });

        Assert.That(Ambient.Current, Is.Null);
        Assert.That((task.IsCompleted, outcome), Is.EqualTo((false, (Outcome?) null)));

        gate.SetResult(true);

        Assert.That(await task, Is.EqualTo(42));
        Assert.That(outcome, Is.EqualTo(Outcome.Committed));
    }

    [Test]
    public async Task AFailureRollsBackAndIsInTheTask([Values] bool beforeTheFirstAwait)
    {
        Outcome? outcome = null;
        var exception = new InvalidOperationException();

        Task Work(ITransactionStatus status)
        {
            Ambient.Current.TransactionCompleted += (_, e) => outcome = e.Transaction.TransactionInformation.Status;
            return beforeTheFirstAwait ? throw exception : FailLater();
        }

        async Task FailLater()
        {
            await Task.Yield();
            throw exception;
        }

        Task task = _template.ExecuteAsync(Work);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(exception));
        Assert.That(outcome, Is.EqualTo(Outcome.Aborted));
    }

    [Test]
    public async Task AnInnerCallJoinsTheTransaction()
    {
        await _template.ExecuteAsync(async outer =>
        {
            string transaction = Ambient.Current.TransactionInformation.LocalIdentifier;
            await Task.Yield();

            await _template.ExecuteAsync(async inner =>
            {
                await Task.Yield();
                Assert.That((outer.IsNewTransaction, inner.IsNewTransaction), Is.EqualTo((true, false)));
                Assert.That(Ambient.Current.TransactionInformation.LocalIdentifier, Is.EqualTo(transaction));
            });
        });

        Assert.That(Ambient.Current, Is.Null);
    }

    [Test]
    public async Task ACallbackWithoutATaskRollsBack()
    {
        Outcome? outcome = null;

        Task task = _template.ExecuteAsync(_ =>
        {
            Ambient.Current.TransactionCompleted += (_, e) => outcome = e.Transaction.TransactionInformation.Status;
            return null;
        });

        await Assert.ThatAsync(() => task, Throws.InvalidOperationException);
        Assert.That(outcome, Is.EqualTo(Outcome.Aborted));
    }

    [Test]
    public void AnotherManagerIsRefusedByTheCall()
    {
        var manager = new CallCountingTransactionManager();
        var template = new TransactionTemplate(manager);

        Assert.That(() => { _ = template.ExecuteAsync(_ => Task.CompletedTask); }, Throws.TypeOf<TransactionUsageException>()
            .With.Message.Contains("ExecuteAsync")
            .And.Message.Contains(nameof(TxScopeTransactionManager)));
        Assert.That(manager.begun, Is.Zero);
    }

    [Test]
    public void AsyncFlowOptionSuppressIsRefused()
    {
        _template.AsyncFlowOption = System.Transactions.TransactionScopeAsyncFlowOption.Suppress;

        Assert.That(() => { _ = _template.ExecuteAsync(_ => Task.CompletedTask); },
            Throws.TypeOf<TransactionUsageException>().With.Message.Contains("AsyncFlowOption"));
        Assert.That(Ambient.Current, Is.Null);
    }

    [TestCase(TransactionPropagation.Never)]
    [TestCase(TransactionPropagation.NotSupported)]
    public async Task WithoutATransactionEveryManagerWillDo(TransactionPropagation propagation)
    {
        var manager = new CallCountingTransactionManager();
        var template = new TransactionTemplate(manager) { PropagationBehavior = propagation };

        int result = await template.ExecuteAsync(async _ =>
        {
            await Task.Yield();
            return 1;
        });

        // an empty transaction has nothing to begin or to commit
        Assert.That((result, manager.begun, manager.commits), Is.EqualTo((1, 0, 0)));
    }

    [Test]
    public void ACallbackIsRequired()
    {
        Assert.That(() => { _ = _template.ExecuteAsync(null); }, Throws.ArgumentNullException);
    }
}
