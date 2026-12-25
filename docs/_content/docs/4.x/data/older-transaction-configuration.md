---
title: Older transaction configuration
description: Read and maintain TransactionProxyFactoryObject, and move it to [Transaction].
---

Older applications create a proxy for each service with `TransactionProxyFactoryObject`. It still works. For new code, use [`[Transaction]`](transactions.md).

<!-- snippet: older-transaction-configuration-proxy title="objects.xml" -->
```xml title="objects.xml"
<object id="orderService" type="Spring.Transaction.Interceptor.TransactionProxyFactoryObject, Spring.Data">
  <property name="PlatformTransactionManager" ref="transactionManager" />
  <property name="Target">
    <object type="Shop.OlderTransactions.OrderService, Shop">
      <constructor-arg ref="adoTemplate" />
    </object>
  </property>
  <property name="TransactionAttributes">
    <name-values>
      <add key="Place*" value="PROPAGATION_REQUIRED,timeout_30" />
      <add key="*" value="PROPAGATION_SUPPORTS" />
    </name-values>
  </property>
</object>
```
<!-- endsnippet -->

- The object `orderService` is the proxy. The real service is inside `Target`, so nobody can get it without its transaction.
- Each key is the name of a method, or a pattern with `*` at one or both ends. The longest match wins. A method that matches none has no transaction.
- An [async method](../aspects/async.md) that matches throws a `TransactionUsageException`, unless its value is `PROPAGATION_NOT_SUPPORTED` or `PROPAGATION_NEVER`.
- `ProxyTargetType` set to `true` makes a proxy of the class, for services without an interface.

Many such objects often share an abstract parent, with `parent="…"`: see [Share configuration](../container/definition-inheritance.md).

## The format of a value

| Part | Means |
|---|---|
| `PROPAGATION_REQUIRED`, `PROPAGATION_REQUIRES_NEW`, … | [Propagation](transaction-settings.md) |
| `ISOLATION_READCOMMITTED`, `ISOLATION_REPEATABLEREAD`, `ISOLATION_SERIALIZABLE`, … | Isolation, without an underscore inside the level |
| `timeout_30` | Seconds |
| `readOnly` | Read-only |
| `-ArgumentException` | Rolls back for it |
| `+TimeoutException` | Commits in spite of it |

:::caution[A mistake in the isolation level is silent]
An unknown level becomes `ReadCommitted`, and so do `ISOLATION_REPEATABLE_READ` and `ISOLATION_SNAPSHOT`. Other mistakes in a value stop the container with an `ObjectCreationException`.
:::

## Replace it

1. Put `[Transaction]` on the methods, with the same settings.
2. Define the service directly, under the name that the proxy had.
3. Add `<tx:attribute-driven>` once.

Both ways can stay side by side, as long as no service has both.
