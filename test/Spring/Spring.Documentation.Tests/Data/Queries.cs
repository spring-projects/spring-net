using System.Data;
using NUnit.Framework;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.Data.Support;

namespace Shop.Queries;

#region queries-dao
public record Product(int Id, string Name, decimal Price);

public class ProductDao(AdoTemplate ado)
{
    public IList<Product> InCategory(string category) =>
        ado.QueryWithRowMapperDelegate(CommandType.Text,
            "select id, name, price from product where category = :category order by name",
            (reader, rowNumber) => new Product(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2)),
            "category", DbType.String, 0, category);
}
#endregion

public class MoreQueries(AdoTemplate ado)
{
    #region queries-one
    public Product ById(int id) =>
        ado.QueryForObjectDelegate(CommandType.Text,
            "select id, name, price from product where id = :id", ToProduct, "id", DbType.Int32, 0, id);

    public Product Find(int id) =>
        ado.QueryWithRowMapperDelegate(CommandType.Text,
            "select id, name, price from product where id = :id", ToProduct, "id", DbType.Int32, 0, id)
        .SingleOrDefault();

    private static Product ToProduct(IDataReader reader, int rowNumber) =>
        new(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2));
    #endregion

    #region queries-scalar
    public long Count() =>
        Convert.ToInt64(ado.ExecuteScalar(CommandType.Text, "select count(*) from product"));
    #endregion

    #region queries-parameters
    public IList<Product> Search(string category, decimal maximum)
    {
        var parameters = ado.CreateDbParameters();
        parameters.AddWithValue("category", category);
        parameters.Add("maximum", DbType.Decimal).Value = maximum;

        return ado.QueryWithRowMapperDelegate(CommandType.Text,
            "select id, name, price from product where category = :category and price <= :maximum order by id",
            ToProduct, parameters);
    }
    #endregion

    #region queries-rows
    public void Export(TextWriter file) =>
        ado.QueryWithRowCallbackDelegate(CommandType.Text, "select name, price from product order by name",
            reader => file.WriteLine($"{reader["name"]};{reader["price"]}"));
    #endregion

    #region queries-extractor
    public IDictionary<string, int> CountByCategory() =>
        ado.QueryWithResultSetExtractorDelegate(CommandType.Text,
            "select category, count(*) from product group by category", reader =>
            {
                var counts = new Dictionary<string, int>();
                while (reader.Read())
                {
                    counts[reader.GetString(0)] = reader.GetInt32(1);
                }

                return counts;
            });
    #endregion
}

public class QueryTests
{
    private AdoTemplate _ado;
    private MoreQueries _queries;

    [SetUp]
    public void SetUp()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=queries.db";
        _ado = new AdoTemplate(provider);
        _ado.ExecuteNonQuery(CommandType.Text, """
            drop table if exists product;
            create table product(id integer primary key, name text, price decimal(10, 2), category text, note text);
            insert into product values (1, 'tea', 4.50, 'drinks', null), (2, 'coffee', 7.25, 'drinks', 'dark'), (3, 'cup', 9, 'kitchen', null);
            """);
        _queries = new MoreQueries(_ado);
    }

    [Test]
    public void Many()
    {
        Assert.That(new ProductDao(_ado).InCategory("drinks"), Is.EqualTo(new[] { new Product(2, "coffee", 7.25m), new Product(1, "tea", 4.50m) }));
        Assert.That(new ProductDao(_ado).InCategory("garden"), Is.Empty);
        Assert.That(_queries.Search("drinks", 5), Is.EqualTo(new[] { new Product(1, "tea", 4.50m) }));
    }

    [Test]
    public void One()
    {
        Assert.That(_queries.ById(1).Name, Is.EqualTo("tea"));
        Assert.That(() => _queries.ById(9), Throws.InstanceOf<EmptyResultDataAccessException>());
        Assert.That(() => _ado.QueryForObjectDelegate(CommandType.Text, "select name from product", (reader, _) => reader.GetString(0)),
            Throws.TypeOf<IncorrectResultSizeDataAccessException>());
        Assert.That(_queries.Find(1).Name, Is.EqualTo("tea"));
        Assert.That(_queries.Find(9), Is.Null);
    }

    [Test]
    public void Scalar()
    {
        Assert.That(_queries.Count(), Is.EqualTo(3));
        Assert.That(_ado.ExecuteScalar(CommandType.Text, "select note from product where id = 9"), Is.Null);
        Assert.That(_ado.ExecuteScalar(CommandType.Text, "select note from product where id = 1"), Is.EqualTo(DBNull.Value));
    }

    [Test]
    public void RowByRow()
    {
        var file = new StringWriter { NewLine = "|" };
        _queries.Export(file);

        Assert.That(file.ToString(), Does.StartWith("coffee;").And.EndsWith("|").And.Contain("tea;"));
        Assert.That(_queries.CountByCategory(), Is.EquivalentTo(new Dictionary<string, int> { ["drinks"] = 2, ["kitchen"] = 1 }));
    }

    [Test]
    public void Null()
    {
        var ado = _ado;
        Assert.That(() => Notes(ado), Throws.InstanceOf<InvalidCastException>());

        #region queries-null
        var notes = ado.QueryWithRowMapperDelegate(CommandType.Text, "select note from product order by id",
            (reader, rowNumber) => reader.IsDBNull(0) ? null : reader.GetString(0));
        #endregion
        Assert.That(notes, Is.EqualTo(new[] { null, "dark", null }));
    }

    [Test]
    public void NullAsADefault()
    {
        var provider = _ado.DbProvider;
        #region queries-null-reader
        var ado = new AdoTemplate(provider) { DataReaderWrapperType = typeof(NullMappingDataReader) };
        #endregion
        Assert.That(Notes(ado), Is.EqualTo(new[] { "", "dark", "" }));
    }

    private static IList<string> Notes(AdoTemplate ado) =>
        ado.QueryWithRowMapperDelegate(CommandType.Text, "select note from product order by id", (reader, _) => reader.GetString(0));

    [Test]
    public void RowNumbersStartAtZero() =>
        Assert.That(_ado.QueryWithRowMapperDelegate(CommandType.Text, "select id from product", (_, rowNumber) => rowNumber), Is.EqualTo(new[] { 0, 1, 2 }));

    [Test]
    public void YourOwnExceptionPasses() =>
        Assert.That(() => _ado.QueryWithRowMapperDelegate<int>(CommandType.Text, "select id from product", (_, _) => throw new FormatException("mine")),
            Throws.TypeOf<FormatException>());
}
