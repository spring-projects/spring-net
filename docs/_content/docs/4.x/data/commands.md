---
title: Run commands and stored procedures
description: Insert, update and delete with AdoTemplate, get a generated key, and call a stored procedure with output parameters.
---

`ExecuteNonQuery` runs a statement that returns no rows, and gives you the number of rows that it changed:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Commands.cs#commands-update[ProductDao.cs]

An update that finds nothing is no error for the database, so check the number. Parameters work as in [queries](queries.md#parameters). For two statements that belong together, use a [transaction](transactions.md).

## Get the generated key

Return it from the same command, and read it with `ExecuteScalar`. This is SQLite:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Commands.cs#commands-key[ProductDao.cs]

On SQL Server, write `insert into product(name) output inserted.id values (@name)`.

## Run one command many times

`Execute` gives you the command. Spring.NET has set its connection and transaction, and disposes it at the end:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Commands.cs#commands-many[ProductDao.cs]

Write the type of the parameter, `(DbCommand command)`. Without it, the call is ambiguous and doesn't compile.

Outside a transaction, each row is saved by itself, and an error in the middle leaves the first ones.

## Call a stored procedure

Pass `CommandType.StoredProcedure` and the name of the procedure. This one returns rows and an output parameter:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Commands.cs#commands-procedure[OrderHistory.cs]

| Method | Parameter |
|---|---|
| `AddWithValue`, `Add` | Input |
| `AddOut` | Output. Text needs a size: `AddOut("name", DbType.String, 50)` |
| `AddInOut` | Both |
| `AddReturn` | The return value |

Read the results with `GetValue` after the call, under the name without prefix. If the procedure returns no rows, call it with `ExecuteNonQuery`. For several results, use `QueryWithResultSetExtractorDelegate`.

## Operation objects

Older applications have a class for each statement, derived from `AdoNonQuery`, `AdoScalar`, `MappingAdoQuery` or `StoredProcedure`. They still work:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Commands.cs#commands-operation[RenameProduct.cs]

- Values go in the order of the declaration. The names in the SQL don't matter for that.
- Methods that end in `ByNamedParam` take a dictionary, whose keys need the prefix: `":name"`.
- One object can be used by several threads once `Compile()` has run.

## Limits

- `AddRange` of the parameters always throws an `InvalidCastException`. Add them one by one.
- There are no async methods.
