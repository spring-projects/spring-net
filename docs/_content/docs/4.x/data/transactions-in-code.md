---
title: Transactions in code
description: Use TransactionTemplate when a transaction covers only a part of a method.
---

Pass the work to a `TransactionTemplate`. Use it when a transaction covers only a part of a method, or without a proxy. Otherwise, [`[Transaction]`](transactions.md) is shorter.

<<< @/test/Spring/Spring.Documentation.Tests/Data/TransactionsInCode.cs#transactions-in-code-template[StockImport.cs]

It commits when the lambda returns. When it throws, it rolls back and passes the exception on. `Execute` returns what the lambda returns, as an `object`; return `null` if there is nothing.

The class gets the [transaction manager](transaction-managers.md) from the container, and needs no `<tx:attribute-driven>`.

## Settings

They mean the same as those of [`[Transaction]`](transaction-settings.md):

<<< @/test/Spring/Spring.Documentation.Tests/Data/TransactionsInCode.cs#transactions-in-code-settings

Set them before the first use, because all threads share them.

:::danger[Not `Execute` with async code]
A lambda that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` compiles, but `Execute` throws a `TransactionUsageException`, with every propagation. It rolls back the transaction that it began or joined. The work has begun by that time: what comes after its first `await` can still run, without a transaction. Use `ExecuteAsync`.
:::

## Async code

With a `TxScopeTransactionManager`, `ExecuteAsync` takes an async lambda, and the transaction ends when its `Task` has ended. It commits on success, and rolls back on an exception or a cancellation:

<<< @/test/Spring/Spring.Documentation.Tests/Data/ScopeTransactions.cs#transactions-in-code-async

What it returns is a `Task`, or a `Task<T>` with the value of the lambda. With the propagations `Never` and `NotSupported`, every manager will do. Otherwise, the call throws wherever [`[Transaction]` would refuse the method](../aspects/async.md#when-the-call-is-refused). With another manager, [open a `TransactionScope`](../aspects/async.md#open-the-transaction-yourself). `ExecuteAsync` is a member of `TransactionTemplate`, not of `ITransactionOperations`.

## Without a lambda

The manager itself also works, if begin and end can't be in one block:

<<< @/test/Spring/Spring.Documentation.Tests/Data/TransactionsInCode.cs#transactions-in-code-manager

End every transaction on the thread that began it. A forgotten one keeps its connection and its locks.
