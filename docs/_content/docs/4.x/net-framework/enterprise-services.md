---
title: Enterprise Services transactions
description: Run declarative transactions in COM+, when components of COM+ must take part.
---

`ServiceDomainPlatformTransactionManager` runs a transaction in Enterprise Services (COM+). Use it only when COM+ components share the transaction. For several databases alone, `TxScopeTransactionManager` does it with less: see [Transaction managers](../data/transaction-managers.md).

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/enterprise-services.xml#enterprise-services-xml[objects.xml]

Methods with [`[Transaction]`](../data/transactions.md) then run in it.

- It is part of the package `Spring.Data`, on .NET Framework only.
- The transactions are distributed, so the service MSDTC must run.
- The Component Services console shows running transactions under `TrackingAppName` and `TrackingComponentName`. `TrackingEnabled` switches that off.
- `NotSupported` doesn't leave the transaction: what the method does is rolled back with it.
- Don't use `Nested`. Without an outer transaction, the method runs with none, and an exception follows at the end. What it has written stays.
- The isolation level `Snapshot` becomes `ReadCommitted`. Only the log says so.

## The way out

Modern .NET has no Enterprise Services. Change the type to `TxScopeTransactionManager`, and read what [distributed transactions](../data/transaction-managers.md#distributed-transactions) need there.
