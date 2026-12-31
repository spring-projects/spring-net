---
title: Query with AdoTemplate
description: Read rows into objects with SQL and a lambda, pass parameters, and handle no row, NULL and large results.
---

Give `AdoTemplate` your SQL and a lambda that makes an object from a row. It opens the connection, runs the command, calls the lambda for each row, and closes everything, also after an error:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-dao{6-9}[ProductDao.cs]

[Connect to a database](providers.md) creates the `AdoTemplate`. One is enough for the whole application: it can be used by several threads. In a [transaction](transactions.md), it uses the connection of the transaction.

:::note[Two classes have this name]
Use `Spring.Data.Generic.AdoTemplate`. The one in `Spring.Data.Core` is older and returns lists without a type. If a file needs both namespaces, write `using AdoTemplate = Spring.Data.Generic.AdoTemplate;`.
:::

## Choose the method

| You expect | Method | If there is no row |
|---|---|---|
| Any number of objects | `QueryWithRowMapperDelegate` | An empty list |
| Exactly one object | `QueryForObjectDelegate` | `EmptyResultDataAccessException` |
| One value | `ExecuteScalar` | `null` |
| Rows that you handle one by one | `QueryWithRowCallbackDelegate` | The lambda is not called |
| Something else | `QueryWithResultSetExtractorDelegate` | You decide |

`QueryForObjectDelegate` throws an `IncorrectResultSizeDataAccessException` for more than one row. The exception for no row derives from it, so one `catch` gets both.

## One object

If a missing row is normal, ask for a list and take its only element. A method in place of the lambda serves several queries:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-one[ProductDao.cs]

`rowNumber` starts at 0.

## One value

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-scalar[ProductDao.cs]

The type depends on the driver, for example `long` or `int` for a count, so convert it. A `NULL` in the database is `DBNull.Value`, and no row is `null`.

## Parameters

For one parameter, pass its name, type, size and value, as above. A size of 0 leaves it to the driver. For several, collect them:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-parameters[ProductDao.cs]

- In the SQL, write the prefix of your database: [`:name` or `@name`](providers.md#names). In C#, leave it out.
- The type is a `DbType`, or the enumeration of the driver, such as `SqlDbType`. With `AddWithValue`, the driver chooses.
- To pass `NULL`, use `DBNull.Value`.

:::danger[Never put values into the SQL text]
Text from a user can change what the statement does. A parameter can't.
:::

## Large results

A list holds all rows in memory. To handle one row at a time, use a callback:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-rows[ProductExport.cs]

To combine rows or read several results, take the whole reader. Here you call `Read()` yourself, and `NextResult()` for the next result:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-extractor[ProductDao.cs]

The connection stays open while the lambda runs. In a transaction, don't call `AdoTemplate` in it: both would use one connection, and SQL Server, for example, refuses that with "There is already an open DataReader". Read a list first.

## NULL

`GetString` and the others throw an exception for `NULL`. Check for it:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-null

Or let all queries of a template return a default, `""` for text and 0 for numbers:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Queries.cs#queries-null-reader

## Errors and limits

- Exceptions of the driver become [database exceptions](exceptions.md) of Spring.NET. Your own exceptions pass unchanged.
- `CommandTimeout`, in seconds, applies to all commands of a template. Without it, the driver decides, usually 30.
- There are no async methods. [Set up data access](index.md) shows how to use another library beside it.
- Methods without `Delegate` in their name take an object, such as an `IRowMapper<T>`, in place of the lambda.
