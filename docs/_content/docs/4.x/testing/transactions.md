---
title: Roll back what a test wrote
description: Run each test in a transaction that is undone at its end, so that the database stays as it was.
---

Derive the test class from [`AbstractTransactionalDbProviderSpringContextTests`](api:Spring.Testing.NUnit.AbstractTransactionalDbProviderSpringContextTests). Each test then runs in a transaction that is rolled back at its end:

<!-- snippet: testing-transactions-rollback title="CustomersTests.cs" {2} -->
```csharp title="CustomersTests.cs" {2}
[TestFixture]
public class CustomersTests : AbstractTransactionalDbProviderSpringContextTests
{
    protected override string[] ConfigLocations => ["file://~/Testing/customers.xml"];

    public ICustomers Customers { get; set; }

    [Test, Repeat(2)]
    public void AddsACustomer()
    {
        Customers.Add("Ada");

        Assert.That(Customers.Count(), Is.EqualTo(1));
    }

    // Runs before the transaction begins: what it writes stays.
    protected override void OnSetUpBeforeTransaction() =>
        AdoTemplate.ExecuteNonQuery(CommandType.Text, "create table if not exists customer(name text)");
}
```
<!-- endsnippet -->

The test runs twice and finds one customer each time.

The container needs one `IDbProvider` and one `IPlatformTransactionManager`, as in [Declarative transactions](../data/transactions.md). Methods with `[Transaction]` join the transaction of the test. The rest works as in [Test with the container](index.md), and MSTest has the same class in `Spring.Testing.Microsoft`.

:::caution[Keep the dependency check on]
With `DependencyCheck = false` and no transaction manager in the container, the test runs without a transaction. What it writes stays, and there is no error.
:::

## In the test

| Call | To |
|---|---|
| `AdoTemplate` | Run SQL in the transaction of the test |
| `SetComplete()` | Commit at the end instead |
| `EndTransaction()` | End the transaction now: roll back, or commit after `SetComplete()` |
| `StartNewTransaction()` | Begin another one after that |
| `DeleteFromTables(["customer"])` | Delete all rows, until the rollback. A later `SetComplete()` throws, in NUnit also in the following tests of the class. **After an earlier `SetComplete()`, the rows are gone for good** |
| `CountRowsInTable("customer")` | Count rows, on SQL Server. Where the database counts in another type than `int`, such as SQLite, it throws an `InvalidCastException` |
| `ExecuteSqlScript("file://~/data.sql", false)` | Run a file with SQL (NUnit only). With `true`, it goes on after an error |

A script is split at lines with `GO`. If it has none, it is split at each `;`, also inside a text, and without those at each line end.

## Before and after

Override these methods, which run in this order:

1. `OnSetUpBeforeTransaction`
2. `OnSetUpInTransaction`
3. the test
4. `OnTearDownInTransaction`
5. `OnTearDownAfterTransaction`

Leave `OnSetUp` and `OnTearDown` alone, in MSTest `OnTestInitialize` and `OnTestCleanup`: they begin and end the transaction.

## What stays in the database

:::caution[Write these tests without `await`]
The transaction belongs to the thread of the test. After an `await`, the test may continue on another thread, where each command has a connection of its own and is kept.
:::

These are not undone either:

- Methods that open [a transaction of their own](../data/transaction-settings.md) with `RequiresNew`.
- Work on other threads.
- Connections that your code opens itself, also with `IDbProvider.CreateConnection()`. [Take the connection from Spring.NET](../data/index.md#use-dapper-ef-core-or-plain-adonet-beside-it) instead.

If the container has no `IDbProvider`, derive from `AbstractTransactionalSpringContextTests`. It has the same transaction, but not `AdoTemplate` and the methods for tables and scripts.
