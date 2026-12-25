---
title: Spring aspects and async methods
description: Why a transaction, retry or cache aspect does not work on an async method, and what to do instead.
---

:::danger[A transaction on an async method commits too early]
`[Transaction]` on a method that returns a `Task` commits when the method returns the `Task`: at the first `await` that has to wait, or at its end. No exception of the method rolls it back. There is no error and no warning.
:::

This is the same in 3.x and 4.0. It is worth a search before you upgrade, because more code becomes async on modern .NET.

## What happens

An aspect runs around the *call* of a method. An async method returns its `Task` at the first `await`, long before the work is done, and every exception goes into the `Task`. For the aspect, the method has always ended well:

<!-- snippet: async-transaction title="Payments.cs" {8} -->
```csharp title="Payments.cs" {8}
public class Payments(AdoTemplate ado) : IPayments
{
    [Transaction]
    public async Task Save(Task bankAnswer)
    {
        ado.ExecuteNonQuery(CommandType.Text, "insert into payment values (1)");
        await bankAnswer; // the transaction is committed here
        throw new InvalidOperationException("nothing is rolled back");
    }
}
```
<!-- endsnippet -->

The row stays in the database.

| Aspect | On an async method |
|---|---|
| `[Transaction]` | Commits at the first `await`; no failure is rolled back |
| `RetryAdvice` | Does not retry: the failure is in the `Task`, which it does not look at |
| `CacheAspect` | Stores the `Task`, also one that fails later |
| `ExceptionHandlerAdvice` | Does not see the exception |
| Your own `IMethodInterceptor` | The code after `Proceed()` runs before the work is done |

## Find them

Search for methods that have both, in your classes and in the names that your `<tx:advice>` elements match:

```text
\[Transaction[^\]]*\]\s*public\s+(override\s+|virtual\s+)?(async|Task|ValueTask)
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

`AdoTemplate` works inside it. Do not put `[Transaction]` on the same method.

This scope runs at the isolation level `Serializable`, and `[Transaction]` at `ReadCommitted`. Pass `TransactionOptions` to the constructor to keep `ReadCommitted`, which locks less.

:::caution[One connection at a time]
Each call of `AdoTemplate` opens a connection. Two that are open together need a [distributed transaction](what-differs.md#distributed-transactions).
:::

## Values that belong to a thread

`LogicalThreadContext` keeps its values for the current thread. After an `await`, the code may continue on another thread, and the values are gone. [What differs on modern .NET](what-differs.md#ambient-state) has a switch for that. The switch does not repair `[Transaction]`.
