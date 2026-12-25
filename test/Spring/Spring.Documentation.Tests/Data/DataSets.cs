using System.Data;
using NUnit.Framework;
using Spring.Data.Common;
using Spring.Data.Generic;

namespace Shop.DataSets;

public class ProductTables(AdoTemplate ado)
{
    #region datasets-read
    public DataTable Load()
    {
        var table = ado.ClassicAdoTemplate.DataTableCreate(CommandType.Text, "select id, name from product order by id");
        table.TableName = "product"; // it has no name yet, and Save needs one
        return table;
    }
    #endregion

    #region datasets-write
    public int Save(DataTable table) =>
        ado.ClassicAdoTemplate.DataTableUpdateWithCommandBuilder(
            table, CommandType.Text, "select id, name from product", null, table.TableName);
    #endregion
}

public class DataSetTests
{
    private AdoTemplate _ado;

    [SetUp]
    public void SetUp()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=datasets.db";
        _ado = new AdoTemplate(provider);
        _ado.ExecuteNonQuery(CommandType.Text, "drop table if exists product; create table product(id integer primary key, name text); insert into product values (1, 'tee'), (2, 'milk')");
    }

    private string Names() => string.Join(",",
        _ado.QueryWithRowMapperDelegate(CommandType.Text, "select name from product order by id", (reader, _) => reader.GetString(0)));

    [Test]
    public void ReadChangeWrite()
    {
        var products = new ProductTables(_ado);
        var table = products.Load();

        table.Rows[0]["name"] = "tea";
        table.Rows[1].Delete();
        table.Rows.Add(3, "coffee");

        Assert.That(products.Save(table), Is.EqualTo(3));
        Assert.That(Names(), Is.EqualTo("tea,coffee"));
    }

    [Test]
    public void ATableWithoutANameIsNotWritten()
    {
        var table = _ado.ClassicAdoTemplate.DataTableCreate(CommandType.Text, "select id, name from product");
        table.Rows.Add(3, "coffee");

        Assert.That(() => new ProductTables(_ado).Save(table), Throws.ArgumentException);
    }

    [Test]
    public void SeveralResults()
    {
        var ado = _ado;
        #region datasets-dataset
        var set = ado.ClassicAdoTemplate.DataSetCreate(CommandType.Text,
            "select id from product; select name from product", ["ids", "names"]);
        #endregion

        Assert.That(set.Tables["ids"]!.Rows, Has.Count.EqualTo(2));
        Assert.That(set.Tables["names"]!.Rows, Has.Count.EqualTo(2));
    }

    [Test]
    public void ErrorsAreThoseOfTheDriver() =>
        Assert.That(() => _ado.ClassicAdoTemplate.DataTableCreate(CommandType.Text, "select * from missing"),
            Throws.InstanceOf<System.Data.SQLite.SQLiteException>());

    // The commands are disposed before their parameters are read back.
    [Test]
    public void OwnCommandsWriteAndThenFail()
    {
        var table = new DataTable("product");
        table.Columns.Add("id", typeof(long));
        table.Columns.Add("name", typeof(string));
        table.Rows.Add(3, "coffee");
        var insert = _ado.CreateDbParameters();
        insert.Add("id", DbType.Int64, 0, "id");
        insert.Add("name", DbType.String, 0, "name");

        Assert.That(() => _ado.ClassicAdoTemplate.DataTableUpdate(table, "product",
            CommandType.Text, "insert into product values (:id, :name)", insert,
            CommandType.Text, null, null,
            CommandType.Text, null, null), Throws.InstanceOf<ObjectDisposedException>());
        Assert.That(Names(), Is.EqualTo("tee,milk,coffee"));
    }
}
