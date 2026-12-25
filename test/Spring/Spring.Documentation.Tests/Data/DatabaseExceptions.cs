using System.Data;
using System.Data.SQLite;
using NUnit.Framework;
using Spring.Dao;
using Spring.Data;
using Spring.Data.Common;
using Spring.Data.Generic;

namespace Shop.DatabaseExceptions;

public class NameTakenException(string name, Exception cause) : Exception($"There is already a customer {name}.", cause);

public class CustomerDao(AdoTemplate ado)
{
    #region exceptions-catch
    public void Add(string name)
    {
        try
        {
            ado.ExecuteNonQuery(CommandType.Text,
                "insert into customer(name) values (:name)", "name", DbType.String, 0, name);
        }
        catch (DataIntegrityViolationException e)
        {
            throw new NameTakenException(name, e);
        }
    }
    #endregion
}

public class DatabaseExceptionTests
{
    private AdoTemplate _ado;

    [SetUp]
    public void SetUp()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=exceptions.db;Default Timeout=1";
        _ado = new AdoTemplate(provider);
        _ado.ExecuteNonQuery(CommandType.Text, "drop table if exists customer; create table customer(name text primary key)");
    }

    [Test]
    public void Duplicate()
    {
        var customers = new CustomerDao(_ado);
        customers.Add("Ada");

        Assert.That(() => customers.Add("Ada"), Throws.InstanceOf<NameTakenException>()
            .With.InnerException.InstanceOf<DataIntegrityViolationException>()
            .And.InnerException.InnerException.InstanceOf<SQLiteException>());
    }

    [Test]
    public void WrongSql() =>
        Assert.That(() => _ado.ExecuteScalar(CommandType.Text, "selct 1"), Throws.InstanceOf<BadSqlGrammarException>()
            .With.Property(nameof(BadSqlGrammarException.Sql)).EqualTo("selct 1"));

    [Test]
    public void UnknownCode() =>
        Assert.That(() => _ado.ExecuteScalar(CommandType.Text, "select name from customer where name = :name"),
            Throws.InstanceOf<UncategorizedAdoException>());

    [Test]
    public void NoConnection()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=no/such/folder/shop.db";

        Assert.That(() => new AdoTemplate(provider).ExecuteScalar(CommandType.Text, "select 1"), Throws.InstanceOf<CannotGetAdoConnectionException>());
    }

    [TestCase(typeof(DeadlockLoserDataAccessException), true)]
    [TestCase(typeof(CannotAcquireLockException), true)]
    [TestCase(typeof(CannotSerializeTransactionException), true)]
    [TestCase(typeof(DataIntegrityViolationException), false)]
    [TestCase(typeof(BadSqlGrammarException), false)]
    public void WorthAnotherTry(Type exception, bool transient) =>
        Assert.That(typeof(TransientDataAccessException).IsAssignableFrom(exception), Is.EqualTo(transient));

    [Test]
    public void AddACode()
    {
        void InsertWrongType() => _ado.ExecuteNonQuery(CommandType.Text,
            "create table if not exists number(id integer primary key); insert into number values ('text')");
        Assert.That(InsertWrongType, Throws.InstanceOf<UncategorizedAdoException>().With.Property(nameof(UncategorizedAdoException.ErrorCode)).EqualTo("20"));

        var provider = _ado.DbProvider;
        #region exceptions-codes
        var codes = provider.DbMetadata.ErrorCodes;
        codes.DataIntegrityViolationCodes = [.. codes.DataIntegrityViolationCodes, "20"];
        #endregion

        Assert.That(InsertWrongType, Throws.InstanceOf<DataIntegrityViolationException>());
        Assert.That(DbProviderFactory.GetDbProvider("SQLite").DbMetadata.ErrorCodes.DataIntegrityViolationCodes, Has.Length.EqualTo(1), "only this provider");
    }
}
