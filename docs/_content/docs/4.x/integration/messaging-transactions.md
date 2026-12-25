---
title: Messages and transactions
description: Send messages only when the database commits, or several messages as one unit.
---

A message is sent at once, even inside a [transaction](../data/transactions.md) that rolls back later. To tie the two together, change two settings.

## Send after the database commits

<!-- snippet: messaging-transactions-configuration title="DatabaseConfiguration.cs" {5,9} -->
```csharp title="DatabaseConfiguration.cs" {5,9}
[ObjectDef(Names = "transactionManager")]
public virtual IPlatformTransactionManager TransactionManager()
    => new AdoPlatformTransactionManager(DbProvider())
    {
        TransactionSynchronization = TransactionSynchronizationState.Always
    };

[ObjectDef]
public virtual NmsTemplate Template() => new(ConnectionFactory()) { SessionTransacted = true };
```
<!-- endsnippet -->

`Always` lets other resources, here the session with the broker, take part in the end of the transaction. `SessionTransacted` makes the template wait for it. With both, the message leaves after the commit:

<!-- snippet: messaging-transactions-database title="Orders.cs" -->
```csharp title="Orders.cs"
[Transaction]
public void Place(string order)
{
    ado.ExecuteNonQuery(CommandType.Text, "insert into orders(name) values (:name)",
        "name", DbType.String, 50, order);
    template.ConvertAndSend("orders", order); // leaves after the commit
}
```
<!-- endsnippet -->

If the transaction rolls back, the message is dropped. This works with `NmsTemplate` only. Don't use `NmsTemplateAsync` in such a transaction: it sends at once, or fails with an `InvalidOperationException`.

:::danger[On .NET Framework]
There, the message is sent at once, even if the transaction rolls back later.

- In a program that isn't a web application, this line at the start corrects it: `Spring.Threading.LogicalThreadContext.SetStorage(new Spring.Threading.ThreadStaticStorage());`
- In a web application, don't change the storage, because `Spring.Web` sets its own. Send the message after the method with `[Transaction]` has returned.
:::

:::caution[Not a distributed transaction]
The database commits first. If the broker can't take the message after that, it is lost: your method still returns without an exception, and only the [log](../container/logging.md) has an error. When this must not happen, store the message in a table in the same transaction, and let a [job](scheduling.md) send it.
:::

## Send from a message handler

In a [listener](receive-messages.md) with `SessionTransacted = true`, a message that the handler sends belongs to the same unit as the one it received: if the handler fails, it isn't sent. For this, give the handler a template of its own, created with the connection factory object of the listener container.

## Send several messages as one unit

Without a database, let an `NmsTransactionManager` handle `[Transaction]`:

<!-- snippet: messaging-transactions-manager title="ShopConfiguration.cs" -->
```csharp title="ShopConfiguration.cs"
[ObjectDef(Names = "transactionManager")]
public virtual IPlatformTransactionManager TransactionManager()
    => new NmsTransactionManager(ConnectionFactory());
```
<!-- endsnippet -->

The template must use the same connection factory object. The isolation level must be `ReadCommitted`, the default; with any other, the transaction fails.
