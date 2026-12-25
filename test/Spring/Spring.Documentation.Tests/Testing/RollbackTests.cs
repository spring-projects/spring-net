using System.Data;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Testing.NUnit;
using Spring.Transaction.Interceptor;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Rollback;

public interface ICustomers
{
    void Add(string name);
    long Count();
}

public class Customers(AdoTemplate ado) : ICustomers
{
    [Transaction]
    public void Add(string name)
    {
        var parameters = ado.CreateDbParameters();
        parameters.AddWithValue("name", name);
        ado.ExecuteNonQuery(CommandType.Text, "insert into customer(name) values (:name)", parameters);
    }

    public long Count() => (long) ado.ExecuteScalar(CommandType.Text, "select count(*) from customer");
}

#region testing-transactions-rollback
[TestFixture]
public class CustomersTests : AbstractTransactionalDbProviderSpringContextTests
{
    protected override string[] ConfigLocations => ["file://~/Testing/customers.xml"];

    public ICustomers Customers { get; set; }

    [Test, Repeat(2)]
    public void AddsACustomer()
    {
        Customers.Add("Ada");

        Assert.That(Customers.Count(), Is.EqualTo(1));
    }

    // Runs before the transaction begins: what it writes stays.
    protected override void OnSetUpBeforeTransaction() =>
        AdoTemplate.ExecuteNonQuery(CommandType.Text, "create table if not exists customer(name text)");
}
#endregion

// The tests of the other pages must not find these containers in the ContextRegistry.
[SetUpFixture]
public class RollbackCleanup
{
    [OneTimeTearDown]
    public void DisposeContainers() => AbstractSpringContextTests.ClearContextCache();
}

// What the page says about the base class.
public class RollbackBaseClassTests
{
    private class Fixture : AbstractTransactionalDbProviderSpringContextTests
    {
        protected override string[] ConfigLocations => ["file://~/Testing/customers.xml"];
        public ICustomers Customers { get; set; }
        public List<string> Calls { get; } = [];

        protected override void OnSetUpBeforeTransaction()
        {
            Calls.Add("before");
            AdoTemplate.ExecuteNonQuery(CommandType.Text, "create table if not exists customer(name text)");
        }

        protected override void OnSetUpInTransaction() => Calls.Add("in");
        protected override void OnTearDownInTransaction() => Calls.Add("end in");
        protected override void OnTearDownAfterTransaction() => Calls.Add("after");

        public void Keep() => SetComplete();
        public void End() => EndTransaction();
        public void Begin() => StartNewTransaction();
        public void Clear() => DeleteFromTables(["customer"]);
        public int CountRows() => CountRowsInTable("customer");

        public void RunScript(string sql, bool continueOnError)
        {
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data.sql"), sql);
            ExecuteSqlScript("file://~/data.sql", continueOnError);
        }

        public bool InTransaction() => TransactionSynchronizationManager.HasResource(applicationContext.GetObject<IDbProvider>());
    }

    private class WithoutTransactionManager : Fixture
    {
        public WithoutTransactionManager() => DependencyCheck = false;

        protected override string[] ConfigLocations => ["without a transaction manager"];

        protected override IConfigurableApplicationContext LoadContextLocations(string[] locations)
        {
            var provider = DbProviderFactory.GetDbProvider("SQLite");
            provider.ConnectionString = "Data Source=customers.db";
            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterSingleton("dbProvider", provider);
            context.Refresh();
            return context;
        }
    }

    private class WithoutDbProvider : AbstractTransactionalSpringContextTests
    {
        protected override string[] ConfigLocations => ["file://~/Testing/customers.xml"];
        public ICustomers Customers { get; set; }
    }

    private Fixture _fixture;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _fixture.SetUp();
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.TearDown();
        _fixture.AdoTemplate.ExecuteNonQuery(CommandType.Text, "delete from customer");
    }

    [Test]
    public void RollsBack()
    {
        _fixture.Customers.Add("Ada");
        _fixture.TearDown();

        Assert.That(_fixture.Customers.Count(), Is.Zero);
        Assert.That(_fixture.Calls, Is.EqualTo(new[] { "before", "in", "end in", "after" }));
    }

    [Test]
    public void SetCompleteCommits()
    {
        _fixture.Customers.Add("Ada");
        _fixture.Keep();
        _fixture.TearDown();

        Assert.That(_fixture.Customers.Count(), Is.EqualTo(1));
    }

    [Test]
    public void SeveralTransactions()
    {
        _fixture.Customers.Add("rolled back");
        _fixture.End();
        Assert.That(_fixture.Customers.Count(), Is.Zero);

        _fixture.Begin();
        _fixture.Customers.Add("kept");
        _fixture.Keep();
        _fixture.End();
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(1));
    }

    [Test]
    public void NoCommitAfterDeleteFromTables()
    {
        _fixture.Clear();

        Assert.That(() => _fixture.Keep(), Throws.InvalidOperationException);
    }

    [Test]
    public void DeletedRowsComeBackUnlessSetCompleteWasCalledBefore()
    {
        _fixture.Customers.Add("Ada");
        _fixture.Keep();
        _fixture.End();

        _fixture.Begin();
        _fixture.Clear();
        _fixture.End();
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(1));

        var second = new Fixture();
        second.SetUp();
        second.Keep();
        second.Clear();
        second.TearDown();
        Assert.That(second.Customers.Count(), Is.Zero);
    }

    [Test]
    public void NoCommitInTheNextTestsOfTheClassEither()
    {
        _fixture.Clear();
        _fixture.TearDown();
        _fixture.SetUp();

        Assert.That(() => _fixture.Keep(), Throws.InvalidOperationException);
    }

    [Test]
    public void NoTransactionWithoutATransactionManagerAndDependencyCheck()
    {
        var fixture = new WithoutTransactionManager();
        fixture.SetUp();
        Assert.That(fixture.InTransaction(), Is.False);

        fixture.AdoTemplate.ExecuteNonQuery(CommandType.Text, "insert into customer(name) values ('Ada')");
        fixture.TearDown();

        Assert.That(_fixture.Customers.Count(), Is.EqualTo(1));
    }

    [Test]
    public void TheClassWithoutADbProviderRollsBackToo()
    {
        _fixture.End();
        var fixture = new WithoutDbProvider();
        fixture.SetUp();
        fixture.Customers.Add("Ada");
        Assert.That(fixture.Customers.Count(), Is.EqualTo(1));
        fixture.TearDown();

        Assert.That(fixture.Customers.Count(), Is.Zero);
    }

    [Test]
    public void ScriptsAreSplitAtGoOrSemicolonOrLineEnd()
    {
        _fixture.RunScript("insert into customer(name) values ('a;b')\nGO\ninsert into customer(name) values ('c')\n", false);
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(2));

        _fixture.RunScript("insert into customer(name)\nvalues ('d'); insert into customer(name) values ('e')", false);
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(4));

        _fixture.RunScript("insert into customer(name) values ('f')\ninsert into customer(name) values ('g')", false);
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(6));
    }

    [Test]
    public void ScriptsAreSplitInsideATextToo()
    {
        const string Script = "insert into customer(name) values ('a;b'); insert into customer(name) values ('c')";

        Assert.That(() => _fixture.RunScript(Script, false), Throws.InstanceOf<DataAccessException>());
        Assert.That(_fixture.Customers.Count(), Is.Zero);

        _fixture.RunScript(Script, true);
        Assert.That(_fixture.Customers.Count(), Is.EqualTo(1));
    }

    // SQL Server returns an int, the others a long or a decimal.
    [Test]
    public void CountRowsInTableNeedsAnInt() => Assert.That(() => _fixture.CountRows(), Throws.TypeOf<InvalidCastException>());

    [Test]
    public async Task TheTransactionBelongsToTheThread()
    {
        var thread = Environment.CurrentManagedThreadId;
        Assert.That(_fixture.InTransaction(), Is.True);

        await Task.Delay(20);

        Assert.That(_fixture.InTransaction(), Is.EqualTo(Environment.CurrentManagedThreadId == thread));
    }
}
