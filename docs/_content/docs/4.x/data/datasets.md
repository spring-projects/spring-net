---
title: DataTable and DataSet
description: Fill a DataTable or DataSet, write its changes back, and what does not work.
---

The methods for `DataTable` and `DataSet` are on `ClassicAdoTemplate`, a property of the usual [`AdoTemplate`](queries.md). It uses the same provider and the same transaction:

<<< @/test/Spring/Spring.Documentation.Tests/Data/DataSets.cs#datasets-read[ProductTables.cs]

Write the changes back with the same `select`. The driver derives the `insert`, `update` and `delete` from it, so the `select` must contain the primary key:

<<< @/test/Spring/Spring.Documentation.Tests/Data/DataSets.cs#datasets-write[ProductTables.cs]

It returns the number of rows written. Without a name for the table, it throws an `ArgumentException`. Use a [transaction](transactions.md) if all rows must be written or none.

Several results become a `DataSet` with a name for each table:

<<< @/test/Spring/Spring.Documentation.Tests/Data/DataSets.cs#datasets-dataset

To fill a table that you already have, use `DataTableFill` or `DataSetFill`. The variants with `WithParams` or `WithParameters` in the name take [parameters](queries.md#parameters).

## What does not work

- **Exceptions are not translated.** You get the one of the driver, such as `SqlException`, and not those of [Database exceptions](exceptions.md).
- **`DataTableUpdate` with your own commands can fail after it has written.** With SQLite, it writes the rows, and then throws an `ObjectDisposedException`. In a transaction, this rolls them back.
