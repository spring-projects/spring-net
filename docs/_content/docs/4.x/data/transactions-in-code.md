---
title: Transactions in code
description: Use TransactionTemplate when a transaction covers only a part of a method.
---

Pass the work to a `TransactionTemplate`. Use it when a transaction covers only a part of a method, or without a proxy. Otherwise, [`[Transaction]`](transactions.md) is shorter.

<!-- snippet: transactions-in-code-template title="StockImport.cs" -->
```csharp title="StockImport.cs"
public class StockImport(AdoTemplate ado, IPlatformTransactionManager transactionManager)
{
    private readonly TransactionTemplate _transactions = new(transactionManager);

    public int Import(IEnumerable<string> products) => (int) _transactions.Execute(status =>
    {
        var count = 0;
        foreach (var product in products)
        {
            count += ado.ExecuteNonQuery(CommandType.Text,
                "insert into product values (:name)", "name", DbType.String, 0, product);
        }

        return count;
    });
}
```
<!-- endsnippet -->

It commits when the lambda returns. When it throws, it rolls back and passes the exception on. `Execute` returns what the lambda returns, as an `object`; return `null` if there is nothing.

The class gets the [transaction manager](transaction-managers.md) from the container, and needs no `<tx:attribute-driven>`.

## Settings

They mean the same as those of [`[Transaction]`](transaction-settings.md):

<!-- snippet: transactions-in-code-settings -->
```csharp
var transactions = new TransactionTemplate(transactionManager)
{
    PropagationBehavior = TransactionPropagation.RequiresNew,
    TransactionIsolationLevel = IsolationLevel.Serializable,
    TransactionTimeout = 30
};

transactions.Execute(status =>
{
    Save("tea");
    status.SetRollbackOnly(); // ends without a commit and without an exception
    return null;
});
```
<!-- endsnippet -->

Set them before the first use, because all threads share them.

:::danger[Not with async code]
A lambda that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` compiles, but `Execute` throws a `TransactionUsageException`, with every propagation. It rolls back the transaction that it began or joined. The work has begun by that time: what comes after its first `await` can still run, without a transaction. Use a [`TransactionScope`](../aspects/async.md) for async code.
:::

## Without a lambda

The manager itself also works, if begin and end can't be in one block:

<!-- snippet: transactions-in-code-manager -->
```csharp
var status = transactionManager.GetTransaction(new DefaultTransactionDefinition());
try
{
    Save("tea");
}
catch
{
    transactionManager.Rollback(status);
    throw;
}

transactionManager.Commit(status);
```
<!-- endsnippet -->

End every transaction on the thread that began it. A forgotten one keeps its connection and its locks.
