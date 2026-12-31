---
title: Messages and transactions
description: Send messages only when the database commits, or several messages as one unit.
---

A message is sent at once, even inside a [transaction](../data/transactions.md) that rolls back later. To tie the two together, change two settings.

## Send after the database commits

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#messaging-transactions-configuration{5,9}[DatabaseConfiguration.cs]

`Always` lets other resources, here the session with the broker, take part in the end of the transaction. `SessionTransacted` makes the template wait for it. With both, the message leaves after the commit:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#messaging-transactions-database[Orders.cs]

If the transaction rolls back, the message is dropped. This works with `NmsTemplate` only. Don't use `NmsTemplateAsync` in such a transaction: it sends at once, or fails with an `InvalidOperationException`.

:::caution[Not a distributed transaction]
The database commits first. If the broker can't take the message after that, it is lost: your method still returns without an exception, and only the [log](../container/logging.md) has an error. When this must not happen, store the message in a table in the same transaction, and let a [job](scheduling.md) send it.
:::

## Send from a message handler

In a [listener](receive-messages.md) with `SessionTransacted = true`, a message that the handler sends belongs to the same unit as the one it received: if the handler fails, it isn't sent. For this, give the handler a template of its own, created with the connection factory object of the listener container.

## Send several messages as one unit

Without a database, let an `NmsTransactionManager` handle `[Transaction]`:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#messaging-transactions-manager[ShopConfiguration.cs]

The template must use the same connection factory object. The isolation level must be `ReadCommitted`, the default; with any other, the transaction fails.
