---
title: Run commands and stored procedures
description: Insert, update and delete with AdoTemplate, get a generated key, and call a stored procedure with output parameters.
---

`ExecuteNonQuery` runs a statement that returns no rows, and gives you the number of rows that it changed:

<!-- snippet: commands-update title="ProductDao.cs" -->
```csharp title="ProductDao.cs"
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
```
<!-- endsnippet -->

An update that finds nothing is no error for the database, so check the number. Parameters work as in [queries](queries.md#parameters). For two statements that belong together, use a [transaction](transactions.md).

## Get the generated key

Return it from the same command, and read it with `ExecuteScalar`. This is SQLite:

<!-- snippet: commands-key title="ProductDao.cs" -->
```csharp title="ProductDao.cs"
public int Add(string name) =>
    Convert.ToInt32(ado.ExecuteScalar(CommandType.Text,
        "insert into product(name) values (:name); select last_insert_rowid()",
        "name", DbType.String, 0, name));
```
<!-- endsnippet -->

On SQL Server, write `insert into product(name) output inserted.id values (@name)`.

## Run one command many times

`Execute` gives you the command. Spring.NET has set its connection and transaction, and disposes it at the end:

<!-- snippet: commands-many title="ProductDao.cs" -->
```csharp title="ProductDao.cs"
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
```
<!-- endsnippet -->

Write the type of the parameter, `(DbCommand command)`. Without it, the call is ambiguous and doesn't compile.

Outside a transaction, each row is saved by itself, and an error in the middle leaves the first ones.

## Call a stored procedure

Pass `CommandType.StoredProcedure` and the name of the procedure. This one returns rows and an output parameter:

<!-- snippet: commands-procedure title="OrderHistory.cs" -->
```csharp title="OrderHistory.cs"
public (IList<string> Products, decimal Total) Of(int customer)
{
    var parameters = ado.CreateDbParameters();
    parameters.AddWithValue("customer", customer);
    parameters.AddOut("total", DbType.Decimal).Scale = 2; // or it is rounded to a whole number

    var products = ado.QueryWithRowMapperDelegate(CommandType.StoredProcedure, "OrdersOfCustomer",
        (reader, rowNumber) => reader.GetString(0), parameters);

    return (products, (decimal) parameters.GetValue("total"));
}
```
<!-- endsnippet -->

| Method | Parameter |
|---|---|
| `AddWithValue`, `Add` | Input |
| `AddOut` | Output. Text needs a size: `AddOut("name", DbType.String, 50)` |
| `AddInOut` | Both |
| `AddReturn` | The return value |

Read the results with `GetValue` after the call, under the name without prefix. If the procedure returns no rows, call it with `ExecuteNonQuery`. For several results, use `QueryWithResultSetExtractorDelegate`.

## Operation objects

Older applications have a class for each statement, derived from `AdoNonQuery`, `AdoScalar`, `MappingAdoQuery` or `StoredProcedure`. They still work:

<!-- snippet: commands-operation title="RenameProduct.cs" -->
```csharp title="RenameProduct.cs"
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
```
<!-- endsnippet -->

- Values go in the order of the declaration. The names in the SQL don't matter for that.
- Methods that end in `ByNamedParam` take a dictionary, whose keys need the prefix: `":name"`.
- One object can be used by several threads once `Compile()` has run.

## Limits

- `AddRange` of the parameters always throws an `InvalidCastException`. Add them one by one.
- There are no async methods.
