using System.Data;
using FakeItEasy;
using NUnit.Framework;
using Spring.Data.Common;
using Spring.Data.Core;

namespace Spring.Transaction.Support;

[TestFixture]
public class TransactionTemplateTests
{
    [Test]
    public void NoTxnMgr()
    {
        TransactionTemplate temp = new TransactionTemplate();
        Assert.Throws<ArgumentException>(() => temp.AfterPropertiesSet());
    }

    [Test]
    public void TxnMgr()
    {
        TransactionTemplate temp = new TransactionTemplate();
        temp.PlatformTransactionManager = A.Fake<IPlatformTransactionManager>();
        temp.AfterPropertiesSet();
    }

    [Test]
    public void ExecuteException()
    {
        IPlatformTransactionManager mock = A.Fake<IPlatformTransactionManager>();

        TransactionTemplate temp = new TransactionTemplate(mock);
        try
        {
            temp.Execute(DummyExceptionMethod);
        }
        catch
        {
        }

        A.CallTo(() => mock.GetTransaction(A<ITransactionDefinition>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => mock.Rollback(A<ITransactionStatus>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ExecuteExceptionRollbackException()
    {
        IPlatformTransactionManager mock = A.Fake<IPlatformTransactionManager>();
        A.CallTo(() => mock.Rollback(A<ITransactionStatus>._)).Throws(new Exception("Rollback"));

        TransactionTemplate temp = new TransactionTemplate(mock);
        try
        {
            temp.Execute(DummyExceptionMethod);
        }
        catch
        {
        }

        A.CallTo(() => mock.GetTransaction(A<ITransactionDefinition>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => mock.Rollback(A<ITransactionStatus>._)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void NullResult()
    {
        IPlatformTransactionManager mock = A.Fake<IPlatformTransactionManager>();
        A.CallTo(() => mock.GetTransaction(A<ITransactionDefinition>._)).Returns(null);

        TransactionTemplate temp = new TransactionTemplate(mock);
        temp.AfterPropertiesSet();
        Assert.That(temp.PlatformTransactionManager, Is.EqualTo(mock));
        Assert.That(temp.Execute(DummyTransactionMethod), Is.Null);

        A.CallTo(() => mock.GetTransaction(A<ITransactionDefinition>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => mock.Commit(A<ITransactionStatus>._)).MustHaveHappenedOnceExactly();
    }

    private static IEnumerable<TestCaseData> AsyncResults()
    {
        yield return new TestCaseData(Task.CompletedTask).SetArgDisplayNames("completed Task");
        yield return new TestCaseData(new TaskCompletionSource<int>().Task).SetArgDisplayNames("running Task<int>");
        yield return new TestCaseData(Task.FromException(new InvalidOperationException())).SetArgDisplayNames("failed Task");
        yield return new TestCaseData(new ValueTask()).SetArgDisplayNames("ValueTask");
        yield return new TestCaseData(new ValueTask<int>(1)).SetArgDisplayNames("ValueTask<int>");
        yield return new TestCaseData(Numbers()).SetArgDisplayNames("IAsyncEnumerable<int>");
        yield return new TestCaseData(SaveAsync()).SetArgDisplayNames("async method");

        static async IAsyncEnumerable<int> Numbers()
        {
            await Task.Yield();
            yield return 1;
        }

        static async Task<int> SaveAsync()
        {
            await Task.Yield();
            return 1;
        }
    }

    [TestCaseSource(nameof(AsyncResults))]
    public void AnAsyncResultRollsBack(object result)
    {
        var manager = new CallCountingTransactionManager();
        var template = new TransactionTemplate(manager);
        var callback = A.Fake<ITransactionCallback>();
        A.CallTo(() => callback.DoInTransaction(A<ITransactionStatus>._)).Returns(result);

        Assert.That(() => template.Execute(_ => result), Throws.TypeOf<TransactionUsageException>()
            .With.Message.Contains("System.Transactions.TransactionScope")
            .And.Message.Contains("ExecuteAsync")
            .And.Message.Contains("https://springframework.net/docs/4.x/aspects/async/"));
        Assert.That((manager.begun, manager.commits, manager.rollbacks), Is.EqualTo((1, 0, 1)));

        Assert.That(() => template.Execute(callback), Throws.TypeOf<TransactionUsageException>());
        Assert.That((manager.begun, manager.commits, manager.rollbacks), Is.EqualTo((2, 0, 2)));
    }

    [TestCase(TransactionPropagation.Never)]
    [TestCase(TransactionPropagation.NotSupported)]
    [TestCase(TransactionPropagation.Supports)]
    public void AnAsyncResultIsRefusedWithoutATransaction(TransactionPropagation propagation)
    {
        var manager = new CallCountingTransactionManager();
        var template = new TransactionTemplate(manager) { PropagationBehavior = propagation };

        Assert.That(() => template.Execute(_ => Task.CompletedTask), Throws.TypeOf<TransactionUsageException>());
        Assert.That((manager.begun, manager.commits, manager.rollbacks), Is.EqualTo((0, 0, 0)));
    }

    [Test]
    public void AnAsyncResultRollsBackTheOuterTransactionThatTheTemplateJoined()
    {
        var connection = A.Fake<IDbConnection>();
        var transaction = A.Fake<IDbTransaction>();
        A.CallTo(() => connection.BeginTransaction(A<IsolationLevel>._)).Returns(transaction);
        var provider = A.Fake<IDbProvider>();
        A.CallTo(() => provider.CreateConnection()).Returns(connection);
        var manager = new AdoPlatformTransactionManager(provider);

        // The outer callback goes on after the exception, and still can't commit.
        Assert.That(() => new TransactionTemplate(manager).Execute(_ =>
        {
            Assert.That(() => new TransactionTemplate(manager).Execute(_ => Task.CompletedTask), Throws.TypeOf<TransactionUsageException>());
            A.CallTo(() => transaction.Rollback()).MustNotHaveHappened();
            return null;
        }), Throws.TypeOf<UnexpectedRollbackException>());

        A.CallTo(() => connection.BeginTransaction(A<IsolationLevel>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => transaction.Rollback()).MustHaveHappenedOnceExactly();
        A.CallTo(() => transaction.Commit()).MustNotHaveHappened();
    }

    /// <summary>The queries of an object-relational mapper are such objects.</summary>
    public class QueryForBoth : List<int>, IAsyncEnumerable<int>
    {
        public IAsyncEnumerator<int> GetAsyncEnumerator(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    [Test]
    public void AResultThatCanAlsoBeReadSynchronouslyCommits()
    {
        var manager = new CallCountingTransactionManager();
        var result = new QueryForBoth();

        Assert.That(new TransactionTemplate(manager).Execute(_ => result), Is.SameAs(result));
        Assert.That((manager.begun, manager.commits, manager.rollbacks), Is.EqualTo((1, 1, 0)));
    }

    public object DummyTransactionMethod(ITransactionStatus status)
    {
        return status;
    }

    public object DummyExceptionMethod(ITransactionStatus status)
    {
        throw new Exception("Bad Error");
    }
}
