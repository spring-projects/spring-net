---
title: Pool objects
description: Share a few expensive objects among many callers, one caller at a time.
---

A pool keeps a fixed number of objects and lends one to each call. Use it for objects that are slow to create and can't be used by two threads at once. Database connections don't need it: ADO.NET pools them.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PoolingTests.cs#pooling-configuration{9,16}[PrinterConfiguration.cs]

The pooled object must be a prototype. All are created at the start.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PoolingTests.cs#pooling-program

Ask by name, because the single printer has the same interface. Every *call* takes a printer, and the next one may get another: keep no state between them.

## Limits

- **When all are in use, the next call waits**, without a time limit.
- **`MaxSize` is required.** Without it, the container doesn't start.
- **Async methods don't work.** The printer goes back when the method returns its `Task`, and another caller gets it while it still prints. A [retry](async.md#aspects-that-wait) calls it again later, although it was given back.

`Active` and `Free` of [`SimplePoolTargetSource`](api:Spring.Aop.Target.SimplePoolTargetSource) count the objects. The pool disposes them with the container.
