---
title: Set up data access
description: The three objects that data access needs, which part to use for what, and how Dapper or EF Core joins in.
---

Data access needs a provider that knows your database, and two objects that use it: `AdoTemplate`, which runs SQL, and a transaction manager. Add the package, and the driver of your database:

```sh
dotnet add package Spring.Data
dotnet add package Microsoft.Data.SqlClient
```

| Object | Does |
|---|---|
| [`IDbProvider`](providers.md) | Creates connections and parameters for one database |
| [`AdoTemplate`](queries.md) | Opens the connection, runs your SQL, closes the connection, translates exceptions |
| [`AdoPlatformTransactionManager`](transaction-managers.md) | Begins and ends the transactions of [`[Transaction]`](transactions.md) |

Create each once. `AdoTemplate` and the transaction manager must get **the same provider object**: two providers with the same connection string don't share a transaction. [Declarative transactions](transactions.md) has the complete configuration, in code and in XML.

## Which part for what

| You want to | Use |
|---|---|
| Write SQL yourself | [`AdoTemplate`](queries.md) |
| Map objects with NHibernate | [`Spring.Data.NHibernate5`](nhibernate.md) |
| Fill a `DataTable` or `DataSet` | [`ClassicAdoTemplate`](datasets.md) |
| Use Dapper or EF Core | Your library, inside the transaction of Spring.NET: see below |

`AdoTemplate` has no async methods. If you need them, use Dapper or EF Core, and [open the transaction yourself](../aspects/async.md).

## Use Dapper, EF Core or plain ADO.NET beside it

Ask `ConnectionUtils`, in the namespace `Spring.Data.Support`, for the connection and its transaction, and use both. This is plain ADO.NET:

<!-- snippet: data-own-connection -->
```csharp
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
```
<!-- endsnippet -->

With other libraries, only the middle changes:

| Library | In place of the command |
|---|---|
| Dapper | `pair.Connection.Execute(sql, values, pair.Transaction)` |
| EF Core | Pass `(DbConnection) pair.Connection` to `UseSqlServer` for the options of the `DbContext`, then call `db.Database.UseTransaction((DbTransaction) pair.Transaction)` |

Without a transaction, `pair.Transaction` is `null`, and `DisposeConnection` closes the connection. Code that opens a connection of its own instead is outside the transaction, and is not rolled back.
