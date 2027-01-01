---
title: Spring aspects and async methods
description: Which aspects wait for the work of an async method, when [Transaction] can, and what to do otherwise.
---

An async method returns its `Task` at the first `await` that has to wait, long before the work is done. An aspect runs around the call, so it has to wait for the `Task`, too. Not every aspect does:

| Aspect | On an async method |
|---|---|
| `[Transaction]`, `<tx:advice>` | [With `TxScopeTransactionManager`](#transactions), the transaction ends when the work is done. Other managers throw |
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
- **A pooled object stays with the call until the task that the caller gets has ended**, also for the later attempts of a retry. Every proxy with a [target source](proxy-factory.md#exchange-the-object-while-the-application-runs) that isn't static releases its object at that time, with or without advice. [Pool objects](pooling.md#async-methods) says what that means for a pool.
- **Nothing waits for an `IAsyncEnumerable<T>`.** For the advice, the method has ended when it returns the stream. An exception that comes while the caller reads it isn't seen.

## Transactions

With a [`TxScopeTransactionManager`](../data/transaction-managers.md#systemtransactions), a method with `[Transaction]` that returns a `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>` has its transaction until that has ended:

<<< @/test/Spring/Spring.Documentation.Tests/Data/ScopeTransactions.cs#async-transaction-scope{3}[AsyncOrders.cs]

- It commits when the work has succeeded. An exception or a cancellation rolls it back, as the [rollback rules](../data/transaction-settings.md#rollback-rules) say.
- `TransactionInterceptor.CurrentTransactionStatus` is that of the method, also after an `await`.
- Await every call that joins the transaction. If one still runs when the transaction commits, everything is rolled back.
- What fails, the commit included, is in the `Task`. A method that throws before it returns a task throws at the call.
- Two connections that are open at the same time need a [distributed transaction](../data/transaction-managers.md#distributed-transactions).
- A manager that you derive from `TxScopeTransactionManager` waits too, so don't bind anything to the thread in its `DoBegin`: the transaction can end on another thread.

### When the call is refused

The call throws a `TransactionUsageException`, and the method doesn't run, if:

- the transaction manager is another one, `HibernateTxScopeTransactionManager` included. Its transaction belongs to a thread, and after an `await`, the method can go on on another one.
- `AsyncFlowOption` is `Suppress`
- `TransactionSynchronization` of the manager isn't `Never`, its default. So `Always`, which [keeps one connection](../data/transaction-managers.md#systemtransactions) for the transaction, rules async methods out.
- the `TxScopeTransactionManager` was created with an `ITransactionScopeAdapter`, as a unit test may do
- the call comes from inside a transaction that another manager has bound to the thread, such as one of `AdoPlatformTransactionManager` or of a Hibernate, NMS or MSMQ transaction manager, or while transaction synchronization is active
- the method returns an `IAsyncEnumerable<T>`, or a class derived from `Task`

With `AdoPlatformTransactionManager`, for example:

<<< @/test/Spring/Spring.Documentation.Tests/Upgrade/AsyncTests.cs#async-transaction{4}[Payments.cs]

If you have `Always` for the one connection, you can:

- Leave it out, if your driver gives the second command the same connection again, as SQL Server does.
- Use a second `TxScopeTransactionManager` without it, for `ExecuteAsync` or for a `<tx:advice>` of its own. This doesn't work inside a transaction that has `Always`: the call is refused there.
- [Open the transaction yourself](#open-the-transaction-yourself). Each `AdoTemplate` call then opens a connection, as without `Always`.

If your driver needs the one connection, as SQLite does, keep the work of `AdoTemplate` synchronous.

### Which methods count

- The return type that the method declares decides. It makes no difference that a task is already complete.
- With `[Transaction]` on a class or an interface, only its async methods can be refused. The others have their transactions.
- The attribute on a method of an interface counts for every class that implements it.
- The propagations `Never` and `NotSupported` are allowed with every manager, because the method then runs without a transaction. To exempt one async method of a class that has the attribute, put `[Transaction(TransactionPropagation.NotSupported)]` on it. Called inside a transaction of `TxScopeTransactionManager`, such a method is outside it until its `Task` has ended. Inside a `TransactionScope` that doesn't flow, such as a plain `new TransactionScope()`, the code after an `await` is sure to be outside only where `[Transaction]` can wait for the method. An async iterator isn't kept out: it runs when the caller reads its `IAsyncEnumerable<T>`, in the caller's transaction.
- `DisposeAsync` counts, too. When `[Transaction]` on the class or `<tx:method name="*">` covers it and the call is refused, `await using` on the proxy fails. Give this method `NotSupported`.
- A type that is also `IEnumerable`, such as a query of an object-relational mapper, isn't taken for async. The transaction then ends before the query is read.

:::danger[`async void` is not recognized]
Its return type doesn't tell that the method is async. The transaction commits at the first `await` that has to wait, and what comes after it runs without a transaction.
:::

### Find the calls that are refused

The exception comes with the first call, not when the container starts. Search for methods that have both, in your classes and in the names that your `<tx:advice>` elements match:

```text
\[Transaction[^\]]*\]\s*(public\s+)?(override\s+|virtual\s+)?(async|Task|ValueTask|IAsyncEnumerable)
```

This finds the attribute on the methods of classes and interfaces. It can also be on a class or an interface itself: check the async methods of those, too.

## When `[Transaction]` can't wait

### Wait outside the transaction

This is the better design anyway: a transaction that waits for a remote system keeps its locks for that long. Do the waiting first, then call a synchronous method that has the transaction:

<<< @/test/Spring/Spring.Documentation.Tests/Upgrade/AsyncTests.cs#async-outside[PaymentService.cs]

The two methods are in two classes, because the aspect works on calls that go through the proxy.

### Open the transaction yourself

If you must wait inside, use the `TransactionScope` of .NET, and let it follow the `await`:

<<< @/test/Spring/Spring.Documentation.Tests/Upgrade/AsyncTests.cs#async-scope[PaymentScope.cs]

`AdoTemplate` works inside it. Take `[Transaction]` off the method.

This scope runs at the isolation level `Serializable`, and `[Transaction]` at `ReadCommitted`. Pass `TransactionOptions` to the constructor to keep `ReadCommitted`, which locks less.

:::caution[One connection at a time]
Each call of `AdoTemplate` opens a connection. Two that are open together need a [distributed transaction](../data/transaction-managers.md#distributed-transactions).
:::

## Values that belong to a thread

What you store in `LogicalThreadContext` can be gone after an `await` as well. [Keep a value for the thread](../reference/utilities.md#keep-a-value-for-the-thread) has a switch for your own values. It changes nothing for `[Transaction]`.
