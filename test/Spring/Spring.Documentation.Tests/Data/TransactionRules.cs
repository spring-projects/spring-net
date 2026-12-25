using System.Data;
using NUnit.Framework;
using Shop.Tests;
using Spring.Aop.Framework;
using Spring.Context.Support;
using Spring.Data.Core;
using Spring.Data.Support;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.TransactionRules;

public interface IPlaces
{
    void OnMethod(Action action);
    void ThroughThis(Action action);
    [Transaction] void OnInterface(Action action);
}

public class Places : IPlaces
{
    [Transaction] public void OnMethod(Action action) => action();
    public void ThroughThis(Action action) => OnMethod(action);
    public void OnInterface(Action action) => action();
}

public interface IOnClass
{
    void Run(Action action);
}

[Transaction]
public class OnClass : IOnClass
{
    public void Run(Action action) => action();
}

public class WithoutAttribute
{
    public void Run(Action action) => action();
}

[Transaction]
public class InheritsTheMethod : WithoutAttribute, IOnClass;

public class NoInterface(string field)
{
    [Transaction] public virtual void Virtual(Action<string> action) => action(field);
    [Transaction] public void NotVirtual(Action<string> action) => action(field);
}

public class TransactionRuleTests
{
    private AdoTemplate _ado;
    private AdoPlatformTransactionManager _manager;

    [SetUp]
    public void SetUp()
    {
        _ado = SampleTransactions.CreateTable("transaction-rules.db");
        _manager = new AdoPlatformTransactionManager(_ado.DbProvider);
    }

    private static bool InTransaction()
    {
        try
        {
            return TransactionAspectSupport.CurrentTransactionStatus != null;
        }
        catch (NoTransactionException)
        {
            return false;
        }
    }

    [Test]
    public void WhereTheAttributeWorks()
    {
        var places = SampleTransactions.Proxy<IPlaces>(new Places(), _manager);

        places.OnMethod(() => Assert.That(InTransaction()));
        places.ThroughThis(() => Assert.That(InTransaction(), Is.False));
        places.OnInterface(() => Assert.That(InTransaction(), Is.False));
        SampleTransactions.Proxy<IOnClass>(new OnClass(), _manager).Run(() => Assert.That(InTransaction()));
        SampleTransactions.Proxy<IOnClass>(new InheritsTheMethod(), _manager).Run(() => Assert.That(InTransaction(), Is.False));
    }

    [Test]
    public void AClassWithoutAnInterfaceNeedsVirtualMethods()
    {
        using var context = new XmlApplicationContext("file://~/Data/transaction-rules.xml");
        var target = context.GetObject<NoInterface>();
        Assert.That(AopUtils.IsAopProxy(target));

        target.Virtual(field =>
        {
            Assert.That(field, Is.EqualTo("set"));
            Assert.That(InTransaction());
        });
        // Runs on the proxy, which has not been given the constructor argument.
        target.NotVirtual(field =>
        {
            Assert.That(field, Is.Null);
            Assert.That(InTransaction(), Is.False);
        });
    }

    [Test]
    public void AnotherProviderObjectIsOutside()
    {
        var other = new AdoTemplate(_ado.DbProvider);
        var outside = new AdoTemplate(Spring.Data.Common.DbProviderFactory.GetDbProvider("SQLite"));
        outside.DbProvider.ConnectionString = _ado.DbProvider.ConnectionString;

        InFailedTransaction(() => other.Insert("same provider"));
        InFailedTransaction(() => outside.Insert("other provider"));
        InFailedTransaction(() => Task.Run(() => _ado.Insert("other thread")).Wait());

        Assert.That(_ado.Entries(), Is.EqualTo(new[] { "other provider", "other thread" }));
    }

    [Test]
    public void OwnAdoNetCode()
    {
        InFailedTransaction(InsertWithOwnCommand);
        Assert.That(_ado.Entries(), Is.Empty);

        InsertWithOwnCommand();
        Assert.That(_ado.Entries(), Is.EqualTo(new[] { "own command" }));
    }

    private void InsertWithOwnCommand()
    {
        var provider = _ado.DbProvider;
        #region data-own-connection
        var pair = ConnectionUtils.GetConnectionTxPair(provider);
        try
        {
            using var command = pair.Connection.CreateCommand();
            command.Transaction = pair.Transaction; // null outside a transaction
            command.CommandText = "insert into product values ('own command')";
            command.ExecuteNonQuery();
        }
        finally
        {
            // Leaves the connection open when it belongs to a transaction.
            ConnectionUtils.DisposeConnection(pair.Connection, provider);
        }
        #endregion
    }

    private void InFailedTransaction(Action action) =>
        Assert.That(() => new TransactionTemplate(_manager).Execute(_ =>
        {
            action();
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);
}
