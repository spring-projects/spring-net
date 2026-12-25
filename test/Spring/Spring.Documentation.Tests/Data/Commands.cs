using System.Collections;
using System.Data;
using System.Data.Common;
using NUnit.Framework;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.Data.Objects;
using DbProviderFactory = Spring.Data.Common.DbProviderFactory;

namespace Shop.Commands;

public class ProductCommands(AdoTemplate ado)
{
    #region commands-update
    public void Rename(int id, string name)
    {
        var parameters = ado.CreateDbParameters();
        parameters.AddWithValue("id", id);
        parameters.AddWithValue("name", name);

        var rows = ado.ExecuteNonQuery(CommandType.Text,
            "update product set name = :name where id = :id", parameters);
        if (rows == 0)
        {
            throw new KeyNotFoundException($"There is no product {id}.");
        }
    }
    #endregion

    #region commands-key
    public int Add(string name) =>
        Convert.ToInt32(ado.ExecuteScalar(CommandType.Text,
            "insert into product(name) values (:name); select last_insert_rowid()",
            "name", DbType.String, 0, name));
    #endregion

    #region commands-many
    public int AddAll(IEnumerable<string> names) => ado.Execute((DbCommand command) =>
    {
        command.CommandText = "insert into product(name) values (:name)";
        var name = command.CreateParameter();
        name.ParameterName = "name";
        command.Parameters.Add(name);

        var rows = 0;
        foreach (var value in names)
        {
            name.Value = value;
            rows += command.ExecuteNonQuery();
        }

        return rows;
    });
    #endregion
}

// Compiled, but not run here: SQLite has no stored procedures.
public class OrderHistory(AdoTemplate ado)
{
    #region commands-procedure
    public (IList<string> Products, decimal Total) Of(int customer)
    {
        var parameters = ado.CreateDbParameters();
        parameters.AddWithValue("customer", customer);
        parameters.AddOut("total", DbType.Decimal).Scale = 2; // or it is rounded to a whole number

        var products = ado.QueryWithRowMapperDelegate(CommandType.StoredProcedure, "OrdersOfCustomer",
            (reader, rowNumber) => reader.GetString(0), parameters);

        return (products, (decimal) parameters.GetValue("total"));
    }
    #endregion
}

#region commands-operation
public class RenameProduct : AdoNonQuery
{
    public RenameProduct(IDbProvider provider)
        : base(provider, "update product set name = :name where id = :id")
    {
        DeclaredParameters.Add("name", DbType.String);
        DeclaredParameters.Add("id", DbType.Int32);
        Compile();
    }

    public void Run(int id, string name) => ExecuteNonQuery(name, id);
}
#endregion

public class CommandTests
{
    private AdoTemplate _ado;
    private ProductCommands _products;

    [SetUp]
    public void SetUp()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=commands.db";
        _ado = new AdoTemplate(provider);
        _ado.ExecuteNonQuery(CommandType.Text, "drop table if exists product; create table product(id integer primary key, name text)");
        _products = new ProductCommands(_ado);
    }

    private IList<string> Names() =>
        _ado.QueryWithRowMapperDelegate(CommandType.Text, "select name from product order by id", (reader, _) => reader.GetString(0));

    [Test]
    public void AddAndRename()
    {
        Assert.That(_products.Add("tea"), Is.EqualTo(1));
        Assert.That(_products.Add("cofee"), Is.EqualTo(2));

        _products.Rename(2, "coffee");

        Assert.That(Names(), Is.EqualTo(new[] { "tea", "coffee" }));
        Assert.That(() => _products.Rename(9, "none"), Throws.InstanceOf<KeyNotFoundException>());
    }

    [Test]
    public void Many()
    {
        Assert.That(_products.AddAll(["tea", "coffee"]), Is.EqualTo(2));
        Assert.That(Names(), Is.EqualTo(new[] { "tea", "coffee" }));
    }

    [Test]
    public void Timeout()
    {
        Assert.That(_ado.Execute((DbCommand command) => command.CommandTimeout), Is.EqualTo(30), "the default of the driver");

        _ado.CommandTimeout = 5;
        Assert.That(_ado.Execute((DbCommand command) => command.CommandTimeout), Is.EqualTo(5));
    }

    [Test]
    public void OperationObject()
    {
        _products.Add("tee");
        var rename = new RenameProduct(_ado.DbProvider);
        rename.Run(1, "tea");
        Assert.That(Names(), Is.EqualTo(new[] { "tea" }));

        // By name, the key needs the prefix of the driver.
        rename.ExecuteNonQueryByNamedParam(new Hashtable { [":id"] = 1, [":name"] = "green tea" });
        Assert.That(Names(), Is.EqualTo(new[] { "green tea" }));
        Assert.That(() => rename.ExecuteNonQueryByNamedParam(new Hashtable { ["id"] = 1, ["name"] = "tea" }),
            Throws.InstanceOf<Spring.Dao.InvalidDataAccessApiUsageException>());
    }

    [Test]
    public void AddRangeDoesNotWork() =>
        Assert.That(() => _ado.CreateDbParameters().AddRange(new object[] { 1, 2 }), Throws.InstanceOf<InvalidCastException>());
}
