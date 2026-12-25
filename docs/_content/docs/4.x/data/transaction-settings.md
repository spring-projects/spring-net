---
title: Propagation, isolation and rollback rules
description: The settings of [Transaction], what they do, and which of them do less than their names say.
---

The settings of `[Transaction]` say what happens when a transaction already exists, how strictly it is isolated, how long it may take, and which exceptions roll it back:

<!-- snippet: transaction-settings-attribute title="OrderService.cs" -->
```csharp title="OrderService.cs"
// Sees no change of others while it runs, and has 30 seconds for its commands.
[Transaction(IsolationLevel.Serializable, Timeout = 30)]
public void CloseMonth(Action work) => work();

// Has a transaction of its own: the entry stays when the caller fails.
[Transaction(TransactionPropagation.RequiresNew)]
public void LogAttempt(string product) => Write("tried " + product);

// Keeps the order when only the mail fails.
[Transaction(NoRollbackFor = [typeof(MailException)])]
public void Place(string product, Action sendMail)
{
    Write("ordered " + product);
    sendMail();
}
```
<!-- endsnippet -->

The defaults are `Required`, `ReadCommitted`, no timeout, and a rollback for every exception. In XML, `<tx:method>` has the attributes `propagation`, `isolation`, `timeout`, `read-only`, `rollback-for` and `no-rollback-for`.

## Propagation

| Value | Inside a transaction | Without one |
|---|---|---|
| `Required` | Joins it | Begins one |
| `RequiresNew` | Begins a second one, which commits by itself | Begins one |
| `Supports` | Joins it | Runs without |
| `NotSupported` | Runs outside it | Runs without |
| `Mandatory` | Joins it | Throws `IllegalTransactionStateException` |
| `Never` | Throws `IllegalTransactionStateException` | Runs without |
| `Nested` | **Throws `NestedTransactionNotSupportedException`** | Begins one |

- `RequiresNew` uses a second connection while the first one waits. If both write to the same rows, the second waits for a lock that the first never gives up. On SQLite, which locks the whole database, do the inner work first.
- `Nested` needs savepoints, which Spring.NET doesn't have.
- `TxScopeTransactionManager` [differs](transaction-managers.md#systemtransactions) for `NotSupported`, `Nested` and the timeout.

## Isolation

The values are those of `System.Data.IsolationLevel`, and the driver decides which of them work. One that it refuses gives a `CannotCreateTransactionException`.

The method that begins the transaction decides. A level on a method that joins is ignored without an error, and so are its timeout and `ReadOnly`.

## Timeout

`Timeout` is in seconds. With ADO.NET and NHibernate transactions, `AdoTemplate` gives each command the time that is left, in place of its own `CommandTimeout`. A command that would start too late throws a `TransactionTimedOutException`.

Nothing interrupts your own code. If the time runs out after the last command, the transaction commits.

## Read-only

With ADO.NET, `ReadOnly = true` does nothing: writing still works. With [NHibernate](nhibernate.md), changed objects are not saved, without an error. SQL, HQL updates and `Save` with an `identity` key still write.

## Rollback rules

`NoRollbackFor` lists exceptions after which the transaction commits. `RollbackFor` lists those that roll back nevertheless. The caller gets the exception in both cases.

- A rule includes derived types. If several match, the closest type wins, and `RollbackFor` when both are as close.
- A rule compares names, and a part is enough: a rule for `MailException` also matches `LostMailExceptionLog`. Choose names that are not part of another.
- Never put `Exception` into `RollbackFor`. It is a part of almost every name, so it cancels `NoRollbackFor`. Without a rule, every exception rolls back anyway.

## Async methods

`[Transaction]` refuses [async methods](../aspects/async.md), except with the propagations `Never` and `NotSupported`. `AsyncFlowOption`, which is for `TxScopeTransactionManager`, doesn't change that.
