---
title: Choose a transaction manager
description: One for ADO.NET, one for NHibernate, one for System.Transactions, and what several databases need.
---

Choose by what takes part in the transaction. For one database and `AdoTemplate`, it is `AdoPlatformTransactionManager`:

| In the transaction | Manager | Package |
|---|---|---|
| One database, with ADO.NET | `AdoPlatformTransactionManager` | `Spring.Data` |
| One database, with NHibernate, also together with ADO.NET | [`HibernateTransactionManager`](nhibernate.md) | `Spring.Data.NHibernate5` |
| Several databases, or a database and a queue | `TxScopeTransactionManager` | `Spring.Data` |
| The same, with NHibernate | `HibernateTxScopeTransactionManager` | `Spring.Data.NHibernate5` |
| Only messages | [Messages and transactions](../integration/messaging-transactions.md) | |

[Declarative transactions](transactions.md) shows where it goes. Your classes don't name it, so you can replace one with another in the configuration.

## System.Transactions

`TxScopeTransactionManager` begins a `TransactionScope` of .NET. Everything that knows `System.Transactions` joins, also Dapper or EF Core with a connection of its own.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: transaction-managers-scope title="ShopConfiguration.cs" -->
```csharp title="ShopConfiguration.cs"
[ObjectDef(Names = "transactionManager")]
public virtual IPlatformTransactionManager TransactionManager() => new TxScopeTransactionManager
{
    // One connection for all commands of a transaction.
    TransactionSynchronization = TransactionSynchronizationState.Always
};
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: transaction-managers-scope-xml title="objects.xml" -->
```xml title="objects.xml"
<!-- "Always": one connection for all commands of a transaction. -->
<object id="transactionManager" type="Spring.Data.Core.TxScopeTransactionManager, Spring.Data">
  <property name="TransactionSynchronization" value="Always" />
</object>
```
<!-- endsnippet -->

:::

::::

Without `Always`, each `AdoTemplate` call opens a connection. SQL Server gives the second call the same one again, but not every driver does: on SQLite, the second insert fails with "database is locked".

With `Always`, the connection stays open until the end. A connection that Dapper or EF Core opens is then a second one, even with the same connection string, and needs a [distributed transaction](#distributed-transactions). Give them [the connection of Spring.NET](index.md#use-dapper-ef-core-or-plain-adonet-beside-it), or leave `Always` out on SQL Server.

Three [settings](transaction-settings.md) work differently with this manager:

- `NotSupported` doesn't leave the transaction: what the method does is rolled back with it. With `Always`, it opens a second connection.
- `Nested` always throws.
- `Timeout` doesn't reach the commands. When it has passed, everything is rolled back, and the commit throws an `UnexpectedRollbackException`. Without a `Timeout`, this happens after 10 minutes, the maximum of .NET.

With `Always`, a method that writes can't join a transaction that is `ReadOnly`: it throws an `IllegalTransactionStateException`.

A transaction of `AdoPlatformTransactionManager` inside the scope doesn't leave it, not even with `RequiresNew`: the connection that it opens enlists in the scope.

## Distributed transactions

As soon as a second connection takes part, .NET needs the coordinator of Windows (MSDTC).

| | What happens |
|---|---|
| .NET Framework | It is used if it runs and allows access |
| Modern .NET on Windows | The same, if the program allows it once, at its start: `System.Transactions.TransactionManager.ImplicitDistributedTransactions = true`. Otherwise a `NotSupportedException`; from `AdoTemplate`, it is inside a `CannotGetAdoConnectionException` |
| Modern .NET elsewhere | Not possible |

Spring.NET doesn't set this for you, and isn't tested with it.

Often nobody wanted it: two connection strings that differ a little are two connections. EF Core 10 adds an application name to its connection string. Set `Application Name` yourself, and it stays the same.

Without the coordinator, write to one database, record there what is left to do, and do that in a second transaction.

## Two databases, each on its own

Create a manager for each. `[Transaction]` can't name one, so use [`<tx:advice>`](transactions.md#without-the-attribute) twice, each with its `transaction-manager` and its own pointcut. A method then has a transaction in one of them.
