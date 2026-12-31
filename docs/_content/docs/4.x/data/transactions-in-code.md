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

:::danger[Not with async code]
A lambda that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` compiles, but `Execute` throws a `TransactionUsageException`, with every propagation. It rolls back the transaction that it began or joined. The work has begun by that time: what comes after its first `await` can still run, without a transaction. Use a [`TransactionScope`](../aspects/async.md) for async code.
:::

## Without a lambda

The manager itself also works, if begin and end can't be in one block:

<<< @/test/Spring/Spring.Documentation.Tests/Data/TransactionsInCode.cs#transactions-in-code-manager

End every transaction on the thread that began it. A forgotten one keeps its connection and its locks.
