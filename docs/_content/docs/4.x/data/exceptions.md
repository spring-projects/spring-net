---
title: Database exceptions
description: Catch the same exceptions for every database, and see which mistakes they stand for.
---

`AdoTemplate` turns the exception of the driver into one that says what went wrong, the same for every database. You catch it without knowing the error codes:

<!-- snippet: exceptions-catch title="CustomerDao.cs" {8} -->
```csharp title="CustomerDao.cs" {8}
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
```
<!-- endsnippet -->

The exception of the driver is in `InnerException`. All derive from `DataAccessException`, in the namespaces `Spring.Dao` and `Spring.Data`.

## The common ones

| Exception | Cause |
|---|---|
| `DataIntegrityViolationException` | A constraint refused the change |
| `DuplicateKeyException` | The same, for a key that exists. Not every database has it, so catch the one above, from which it derives |
| `BadSqlGrammarException` | A mistake in the SQL, or an unknown table. `Sql` has the statement |
| `DeadlockLoserDataAccessException`, `CannotAcquireLockException` | Another transaction was in the way |
| `CannotGetAdoConnectionException` | [No connection](providers.md#when-it-fails) |
| `EmptyResultDataAccessException`, `IncorrectResultSizeDataAccessException` | [No row, or too many](queries.md#choose-the-method) |
| `UncategorizedAdoException` | Spring.NET doesn't know the code. `ErrorCode` has it |

## Try again or not

`TransientDataAccessException` is the base of those that can go away by themselves, such as a deadlock. Repeat the whole transaction then, not only the last statement. [Retry and exceptions](../aspects/retry-and-exceptions.md) does it with an aspect, which must be outside the transaction.

`NonTransientDataAccessException` is the base of those that come again, such as a violated constraint.

## Add a code

Each provider has a list of codes, and it isn't complete. SQL Server reports a violated foreign key as 547, a missing value as 515, and a duplicate in a unique index as 2601. All three are "uncategorized", until you add them where you create the provider:

<!-- snippet: exceptions-codes title="DatabaseConfiguration.cs" -->
```csharp title="DatabaseConfiguration.cs"
var codes = provider.DbMetadata.ErrorCodes;
codes.DataIntegrityViolationCodes = [.. codes.DataIntegrityViolationCodes, "20"];
```
<!-- endsnippet -->

This sample adds 20, a value of the wrong type on SQLite. It changes only this provider.

## Where it doesn't happen

- In the methods for [`DataTable` and `DataSet`](datasets.md).
- In code that uses a connection directly, Dapper and EF Core included.
- With [NHibernate](nhibernate.md), except at the commit, in classes with `[Repository]` and in `HibernateTemplate`. The last two do not know codes that you added.
