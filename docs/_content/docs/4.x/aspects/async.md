---
title: Spring aspects and async methods
description: Which aspects wait for the work of an async method, why [Transaction] refuses one, and what to do instead.
---

An async method returns its `Task` at the first `await` that has to wait, long before the work is done. An aspect runs around the call, so it has to wait for the `Task`, too. Not every aspect does:

| Aspect | On an async method |
|---|---|
| `[Transaction]`, `<tx:advice>` | Throws a `TransactionUsageException` |
| [`RetryAdvice`](retry-and-exceptions.md) | Calls the method again when the `Task` fails |
| [`ExceptionHandlerAdvice`](retry-and-exceptions.md#translate-exceptions) | Applies its rules to the exception in the `Task` |
| [`IAfterReturningAdvice`, `IThrowsAdvice`](advice.md#async-methods) | Run when the work is done |
| [`[CacheResult]`, `[CacheResultItems]`, `[CacheParameter]`](caching.md#async-methods) | Store the result, the items or the argument when the work has succeeded |
| [`[InvalidateCache]`](caching.md#async-methods) | Removes the entry when the work has succeeded |
| [`SimpleLoggingAdvice`](logging-and-validation.md#log-calls) | Logs the exit, or the exception, when the work has ended |
| Translation of persistence exceptions, as for a `[Repository]` | Translates the exception in the `Task` |
| Your own `IMethodInterceptor` | The code after `Proceed()` runs before the work is done |

## Aspects that wait

`RetryAdvice`, `ExceptionHandlerAdvice`, `IAfterReturningAdvice`, `IThrowsAdvice`, `SimpleLoggingAdvice`, the translation of persistence exceptions and the attributes of the cache wait for a method that declares `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>` as its return type. No thread is blocked meanwhile, and you configure nothing. The caller gets a `Task` that ends when the advice is done, too.

- **Cancellation counts as an exception**, a `TaskCanceledException` or an `OperationCanceledException`. The name `Canceled` in a rule matches both, and so does `Exception`: a retry with that name repeats a cancelled call. Without a rule, the caller's task is cancelled as before.
- **Another thread can run the advice**, and a second attempt of the method. What belongs to the thread of the caller isn't there: the context of the user interface, `HttpContext.Current`, or [`AopContext.CurrentProxy`](proxies.md). An `AsyncLocal<T>` keeps its value.
- **A pooled target is given back when the method returns its `Task`.** The rest of the work and every later attempt of a retry use an object that another caller can have. [Pooled objects](pooling.md#limits) and async methods don't go together.
- **Nothing waits for an `IAsyncEnumerable<T>`.** For the advice, the method has ended when it returns the stream. An exception that comes while the caller reads it isn't seen.

## Why transactions refuse

A method with `[Transaction]` must be synchronous. A call to one that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` throws a `TransactionUsageException`, and the method doesn't run. The transaction belongs to a thread, and after an `await`, the rest of the method can run on another one:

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

### Which methods are refused

- The return type that the method declares decides. It makes no difference that a task is already complete.
- With `[Transaction]` on a class or an interface, only its async methods throw. The others have their transactions.
- The attribute on a method of an interface counts for every class that implements it.
- The propagations `Never` and `NotSupported` are allowed, because the method then runs without a transaction. To exempt one async method of a class that has the attribute, put `[Transaction(TransactionPropagation.NotSupported)]` on it.
- `DisposeAsync` counts, too. When `[Transaction]` on the class or `<tx:method name="*">` covers it, `await using` on the proxy fails. Give this method `NotSupported`.
- A type that is also `IEnumerable`, such as a query of an object-relational mapper, isn't refused. The transaction then ends before the query is read.

:::danger[`async void` is not recognized]
Its return type doesn't tell that the method is async. The transaction commits at the first `await` that has to wait, and what comes after it runs without a transaction.
:::

### Find them

The exception comes with the first call, not when the container starts. Search for methods that have both, in your classes and in the names that your `<tx:advice>` elements match:

```text
\[Transaction[^\]]*\]\s*(public\s+)?(override\s+|virtual\s+)?(async|Task|ValueTask|IAsyncEnumerable)
```

This finds the attribute on the methods of classes and interfaces. It can also be on a class or an interface itself: check the async methods of those, too.

## Use a transaction in async code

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
