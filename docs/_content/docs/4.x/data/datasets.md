---
title: DataTable and DataSet
description: Fill a DataTable or DataSet, write its changes back, and what does not work.
---

The methods for `DataTable` and `DataSet` are on `ClassicAdoTemplate`, a property of the usual [`AdoTemplate`](queries.md). It uses the same provider and the same transaction:

<!-- snippet: datasets-read title="ProductTables.cs" -->
```csharp title="ProductTables.cs"
public DataTable Load()
{
    var table = ado.ClassicAdoTemplate.DataTableCreate(CommandType.Text, "select id, name from product order by id");
    table.TableName = "product"; // it has no name yet, and Save needs one
    return table;
}
```
<!-- endsnippet -->

Write the changes back with the same `select`. The driver derives the `insert`, `update` and `delete` from it, so the `select` must contain the primary key:

<!-- snippet: datasets-write title="ProductTables.cs" -->
```csharp title="ProductTables.cs"
public int Save(DataTable table) =>
    ado.ClassicAdoTemplate.DataTableUpdateWithCommandBuilder(
        table, CommandType.Text, "select id, name from product", null, table.TableName);
```
<!-- endsnippet -->

It returns the number of rows written. Without a name for the table, it throws an `ArgumentException`. Use a [transaction](transactions.md) if all rows must be written or none.

Several results become a `DataSet` with a name for each table:

<!-- snippet: datasets-dataset -->
```csharp
var set = ado.ClassicAdoTemplate.DataSetCreate(CommandType.Text,
    "select id from product; select name from product", ["ids", "names"]);
```
<!-- endsnippet -->

To fill a table that you already have, use `DataTableFill` or `DataSetFill`. The variants with `WithParams` or `WithParameters` in the name take [parameters](queries.md#parameters).

## What does not work

- **Exceptions are not translated.** You get the one of the driver, such as `SqlException`, and not those of [Database exceptions](exceptions.md).
- **`DataTableUpdate` with your own commands can fail after it has written.** With SQLite, it writes the rows, and then throws an `ObjectDisposedException`. In a transaction, this rolls them back.
