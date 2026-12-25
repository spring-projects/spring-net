using System.Data;
using NUnit.Framework;
using Shop.Tests;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.TransactionsInCode;

#region transactions-in-code-template
public class StockImport(AdoTemplate ado, IPlatformTransactionManager transactionManager)
{
    private readonly TransactionTemplate _transactions = new(transactionManager);

    public int Import(IEnumerable<string> products) => (int) _transactions.Execute(status =>
    {
        var count = 0;
        foreach (var product in products)
        {
            count += ado.ExecuteNonQuery(CommandType.Text,
                "insert into product values (:name)", "name", DbType.String, 0, product);
        }

        return count;
    });
}
#endregion

public class TransactionsInCodeTests
{
    private AdoTemplate _ado;
    private AdoPlatformTransactionManager _manager;

    [SetUp]
    public void SetUp()
    {
        _ado = SampleTransactions.CreateTable("transactions-in-code.db");
        _manager = new AdoPlatformTransactionManager(_ado.DbProvider);
    }

    private void Save(string product) => _ado.Insert(product);

    [Test]
    public void CommitsAndReturnsTheResult()
    {
        Assert.That(new StockImport(_ado, _manager).Import(["tea", "milk"]), Is.EqualTo(2));
        Assert.That(_ado.Entries(), Has.Count.EqualTo(2));
    }

    [Test]
    public void AnExceptionRollsBack()
    {
        static IEnumerable<string> Broken()
        {
            yield return "tea";
            throw new InvalidDataException("line 2");
        }

        Assert.That(() => new StockImport(_ado, _manager).Import(Broken()), Throws.InstanceOf<InvalidDataException>());
        Assert.That(_ado.Entries(), Is.Empty);
    }

    [Test]
    public void SettingsAndRollbackOnly()
    {
        var transactionManager = _manager;
        #region transactions-in-code-settings
        var transactions = new TransactionTemplate(transactionManager)
        {
            PropagationBehavior = TransactionPropagation.RequiresNew,
            TransactionIsolationLevel = IsolationLevel.Serializable,
            TransactionTimeout = 30
        };

        transactions.Execute(status =>
        {
            Save("tea");
            status.SetRollbackOnly(); // ends without a commit and without an exception
            return null;
        });
        #endregion

        Assert.That(_ado.Entries(), Is.Empty);
    }

    [Test]
    public async Task ATaskRollsBack()
    {
        var answer = new TaskCompletionSource<bool>();
        async Task SaveAsync()
        {
            _ado.Insert("tea");
            await answer.Task;
            _ado.Insert("milk");
        }

        Task save = null;
        Assert.That(() => new TransactionTemplate(_manager).Execute(status => save = SaveAsync()), Throws.TypeOf<TransactionUsageException>());
        Assert.That(_ado.Entries(), Is.Empty);

        answer.SetResult(true);
        await save;
        Assert.That(_ado.Entries(), Is.EqualTo(new[] { "milk" }), "what runs after the await has no transaction");
    }

    [Test]
    public void TheManagerItself()
    {
        var transactionManager = _manager;
        #region transactions-in-code-manager
        var status = transactionManager.GetTransaction(new DefaultTransactionDefinition());
        try
        {
            Save("tea");
        }
        catch
        {
            transactionManager.Rollback(status);
            throw;
        }

        transactionManager.Commit(status);
        #endregion

        Assert.That(_ado.Entries(), Has.Count.EqualTo(1));
    }
}
