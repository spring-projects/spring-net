---
title: Spring aspects and async methods
description: Why [Transaction] refuses an async method, why a retry or cache aspect does not work on one, and what to do instead.
---

A method with `[Transaction]` must be synchronous. A call to one that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` throws a `TransactionUsageException`, and the method doesn't run. The other aspects accept such a method, but they don't wait for its work.

## Why

An aspect runs around the *call* of a method. An async method returns its `Task` at the first `await` that has to wait, long before the work is done, and every exception goes into the `Task`. For the aspect, the method has always ended well. A transaction would commit too early, and no failure would roll it back. So it doesn't begin:

<!-- snippet: async-transaction title="Payments.cs" {4} -->
```csharp title="Payments.cs" {4}
public class Payments(AdoTemplate ado) : IPayments
{
    [Transaction]
    public async Task Save(Task bankAnswer) // throws a TransactionUsageException
    {
        ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
        await bankAnswer;
    }
}
```
<!-- endsnippet -->

| Aspect | On an async method |
|---|---|
| `[Transaction]`, `<tx:advice>` | Throws a `TransactionUsageException` |
| `RetryAdvice` | Does not retry: the failure is in the `Task`, which it does not look at |
| `CacheAspect` | Stores the `Task`, also one that fails later |
| `ExceptionHandlerAdvice` | Does not see the exception |
| Your own `IMethodInterceptor` | The code after `Proceed()` runs before the work is done |

## Which methods are refused

- The return type that the method declares decides. It makes no difference that a task is already complete.
- With `[Transaction]` on a class, only its async methods throw. The others have their transactions.
- The propagations `Never` and `NotSupported` are allowed, because the method then runs without a transaction. To exempt one async method of a class that has the attribute, put `[Transaction(TransactionPropagation.NotSupported)]` on it.
- `DisposeAsync` counts, too. When `[Transaction]` on the class or `<tx:method name="*">` covers it, `await using` on the proxy fails. Give this method `NotSupported`.
- A type that is also `IEnumerable`, such as a query of an object-relational mapper, isn't refused. The transaction then ends before the query is read.

:::danger[`async void` is not recognized]
Its return type doesn't tell that the method is async. The transaction commits at the first `await` that has to wait, and what comes after it runs without a transaction.
:::

## Find them

The exception comes with the first call, not when the container starts. Search for methods that have both, in your classes and in the names that your `<tx:advice>` elements match:

```text
\[Transaction[^\]]*\]\s*public\s+(override\s+|virtual\s+)?(async|Task|ValueTask|IAsyncEnumerable)
```

This finds the attribute on methods. It can also be on a class: check the async methods of those classes, too.

## What to do instead

### Wait outside the transaction

This is the better design anyway: a transaction that waits for a remote system keeps its locks for that long. Do the waiting first, then call a synchronous method that has the transaction:

<!-- snippet: async-outside title="PaymentService.cs" -->
```csharp title="PaymentService.cs"
public class PaymentStore(AdoTemplate ado) : IPaymentStore
{
    [Transaction]
    public void Save()
    {
        ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
        ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (2)");
    }
}

public class PaymentService(IPaymentStore store)
{
    public async Task Pay(Task bankAnswer)
    {
        await bankAnswer; // no transaction is open while this waits
        store.Save();     // all or nothing
    }
}
```
<!-- endsnippet -->

The two methods are in two classes, because the aspect works on calls that go through the proxy.

### Open the transaction yourself

If you must wait inside, use the `TransactionScope` of .NET, and let it follow the `await`:

<!-- snippet: async-scope title="PaymentScope.cs" -->
```csharp title="PaymentScope.cs"
public async Task Save(Task bankAnswer)
{
    using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

    ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
    await bankAnswer;

    scope.Complete(); // not reached when the bank refuses, and the insert is undone
}
```
<!-- endsnippet -->

`AdoTemplate` works inside it. Take `[Transaction]` off the method.

This scope runs at the isolation level `Serializable`, and `[Transaction]` at `ReadCommitted`. Pass `TransactionOptions` to the constructor to keep `ReadCommitted`, which locks less.

:::caution[One connection at a time]
Each call of `AdoTemplate` opens a connection. Two that are open together need a [distributed transaction](../data/transaction-managers.md#distributed-transactions).
:::

## Values that belong to a thread

What you store in `LogicalThreadContext` can be gone after an `await` as well. [Keep a value for the thread](../reference/utilities.md#keep-a-value-for-the-thread) has a switch for your own values. It changes nothing for `[Transaction]`.
