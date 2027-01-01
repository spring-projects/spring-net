using NUnit.Framework;
using Shop.Tests;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.ScopeTransactions;

[Configuration]
public class ScopeConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=scope.db;Default Timeout=1";
        return provider;
    }

    [ObjectDef]
    public virtual AdoTemplate AdoTemplate() => new(DbProvider());

    #region transaction-managers-scope
    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager() => new TxScopeTransactionManager
    {
        // One connection for all commands of a transaction.
        TransactionSynchronization = TransactionSynchronizationState.Always
    };
    #endregion
}

public interface IAsyncOrders
{
    Task Save(Task answer);
}

#region async-transaction-scope
public class AsyncOrders(AdoTemplate ado) : IAsyncOrders
{
    [Transaction]
    public async Task Save(Task answer)
    {
        ado.Insert("saved");
        await answer; // the transaction is still open, and rolls back if this fails
    }
}
#endregion

public class ScopeTransactionTests
{
    [Test]
    public void Code()
    {
        using var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(ScopeConfiguration));
        context.Refresh();

        Check(context);
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Data/scope.xml");

        Check(context);
    }

    private static void Check(IApplicationContext context)
    {
        var ado = SampleTransactions.CreateTable("scope.db");
        ado = new AdoTemplate(ado.DbProvider);
        var transactions = new TransactionTemplate(context.GetObject<IPlatformTransactionManager>());

        transactions.Execute(_ =>
        {
            Assert.That(System.Transactions.Transaction.Current, Is.Not.Null);
            ado.Insert("one");
            ado.Insert("two");
            return null;
        });
        Assert.That(() => transactions.Execute(_ =>
        {
            ado.Insert("three");
            ado.Insert("four");
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(ado.Entries(), Is.EqualTo(new[] { "one", "two" }));
    }

    private static TransactionTemplate Transactions(IPlatformTransactionManager manager, TransactionPropagation propagation) =>
        new(manager) { PropagationBehavior = propagation };

    [Test]
    public void NotSupportedLeavesTheTransaction()
    {
        var ado = SampleTransactions.CreateTable("scope-not-supported.db");
        var manager = new TxScopeTransactionManager();

        Assert.That(() => Transactions(manager, TransactionPropagation.Required).Execute(_ =>
        {
            // Before the transaction writes: SQLite has one writer at a time.
            Transactions(manager, TransactionPropagation.NotSupported).Execute(_ =>
            {
                ado.Insert("tried");
                return null;
            });
            ado.Insert("ordered");
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(ado.Entries(), Is.EqualTo(new[] { "tried" }));
    }

    [Test]
    public void AfterTheTimeoutNothingIsCommitted()
    {
        var ado = SampleTransactions.CreateTable("scope-timeout.db");
        var transactions = new TransactionTemplate(new TxScopeTransactionManager()) { TransactionTimeout = 1 };

        Assert.That(() => transactions.Execute(_ =>
        {
            ado.Insert("late");
            // .NET checks the time only about every half second.
            Thread.Sleep(3000);
            return null;
        }), Throws.InstanceOf<UnexpectedRollbackException>());

        Assert.That(ado.Entries(), Is.Empty);
    }

    [Test]
    public void NoWriterInAReadOnlyTransaction()
    {
        var manager = new TxScopeTransactionManager { TransactionSynchronization = TransactionSynchronizationState.Always };
        var reads = new TransactionTemplate(manager) { ReadOnly = true };

        Assert.That(() => reads.Execute(_ => new TransactionTemplate(manager).Execute(_ => null)), Throws.InstanceOf<IllegalTransactionStateException>());
    }

    [Test]
    public void NestedDoesNotWork()
    {
        Assert.That(() => Transactions(new TxScopeTransactionManager(), TransactionPropagation.Nested).Execute(_ => null),
            Throws.InstanceOf<CannotCreateTransactionException>());
    }

    [Test]
    public async Task AnAsyncMethodHasItsTransactionUntilItsTaskHasEnded()
    {
        var ado = SampleTransactions.CreateTable("scope-async.db");
        var orders = SampleTransactions.Proxy<IAsyncOrders>(new AsyncOrders(ado), new TxScopeTransactionManager());
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        Task refused = orders.Save(answer.Task);
        answer.SetException(new TimeoutException());

        await Assert.ThatAsync(() => refused, Throws.TypeOf<TimeoutException>());
        Assert.That(ado.Entries(), Is.Empty);

        await orders.Save(Task.Delay(1));
        Assert.That(ado.Entries(), Is.EqualTo(new[] { "saved" }));
    }

    [Test]
    public async Task ExecuteAsyncWaitsForTheWork()
    {
        var ado = SampleTransactions.CreateTable("scope-execute-async.db");
        var transactionManager = new TxScopeTransactionManager();

        #region transactions-in-code-async
        var template = new TransactionTemplate(transactionManager);

        await template.ExecuteAsync(async status =>
        {
            ado.Insert("tea");
            await Task.Delay(1); // for example, a call to another system
        });
        #endregion

        await Assert.ThatAsync(() => template.ExecuteAsync(async _ =>
        {
            ado.Insert("milk");
            await Task.Yield();
            throw new TimeoutException();
        }), Throws.TypeOf<TimeoutException>());
        Assert.That(ado.Entries(), Is.EqualTo(new[] { "tea" }));
    }

    [Test]
    public void TwoDatabasesWithATransactionEach()
    {
        using var context = new XmlApplicationContext("file://~/Data/two-databases.xml");
        var orders = SampleTransactions.CreateTable("two-orders.db");
        var stock = SampleTransactions.CreateTable("two-stock.db");

        Assert.That(() => context.GetObject<IWriter>("orders").WriteAndFail(), Throws.InvalidOperationException);
        Assert.That(() => context.GetObject<IWriter>("stock").WriteAndFail(), Throws.InvalidOperationException);
        context.GetObject<IWriter>("stock").Write();

        Assert.That(orders.Entries(), Is.Empty);
        Assert.That(stock.Entries(), Has.Count.EqualTo(1));
    }
}

public interface IWriter
{
    void Write();
    void WriteAndFail();
}

public class OrderWriter(AdoTemplate ado) : IWriter
{
    public void Write() => ado.Insert("written");

    public void WriteAndFail()
    {
        Write();
        throw new InvalidOperationException("roll back");
    }
}

public class StockWriter(AdoTemplate ado) : OrderWriter(ado), IWriter
{
    // Declared here so that the pointcut finds them by the name of this class.
    public new void Write() => base.Write();
    public new void WriteAndFail() => base.WriteAndFail();
}
