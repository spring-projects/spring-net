---
title: Pool objects
description: Share a few expensive objects among many callers, one caller at a time.
---

A pool keeps a fixed number of objects and lends one to each call. Use it for objects that are slow to create and can't be used by two threads at once. Database connections don't need it: ADO.NET pools them.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PoolingTests.cs#pooling-configuration{9,16}[PrinterConfiguration.cs]

The pooled object must be a prototype. All are created at the start.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PoolingTests.cs#pooling-program

Ask by name, because the single printer has the same interface. Every *call* takes a printer, and the next one may get another: keep no state between them.

## Async methods

A method that declares `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>` keeps its printer until the work behind the returned task has ended, with a result, an exception or a cancellation. The later attempts of a [retry](async.md#aspects-that-wait) use the same printer. The caller's task ends after the printer is back.

With advice, the caller gets the task of the advice. If that can end while the method still works, as after a timeout with `Task.WhenAny` or when advice throws after `Proceed()`, the printer goes back too early.

- **The pool may have to be larger**, because a printer is in use while its method waits.
- **A method can wait for itself.** If it awaits another call of the same pool while all printers are held by methods that do the same, none of them ends.
- **On a UI thread or in a classic ASP.NET request, two calls can deadlock.** A call that waits for a printer blocks the thread that an earlier method needs to go on after its `await`. Use a larger pool, `ConfigureAwait(false)` in the pooled methods, or await one call before you make the next.
- **A task that never ends keeps its printer.**
- **The printer can come back on another thread** than the one that called.
- **Don't pool objects with `async void` methods or ones that return an `IAsyncEnumerable<T>`.** The printer goes back when such a method returns, and another caller can get it while the work goes on. Nobody may ever read a stream, so the pool can't wait for it. The same holds for a task that a method returns as `object`.

## Limits

- **When all are in use, the next call waits**, without a time limit. It blocks its thread, also in async code.
- **`MaxSize` is required.** Without it, the container doesn't start.

`Active` and `Free` of [`SimplePoolTargetSource`](api:Spring.Aop.Target.SimplePoolTargetSource) count the objects. The pool disposes them with the container.
