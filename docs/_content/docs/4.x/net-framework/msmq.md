---
title: MSMQ
description: Send and receive messages of Microsoft Message Queuing, and decide what happens when a handler fails.
---

The package `Spring.Messaging` sends messages with [`MessageQueueTemplate`](api:Spring.Messaging.Core.MessageQueueTemplate), and passes received ones to a method of your class. Windows needs the feature Message Queuing, and the queues must exist: Spring.NET doesn't create them.

## Send

<!-- snippet: msmq-sender title="OrderSender.cs" {3,5} -->
```csharp title="OrderSender.cs" {3,5}
public class OrderSender(MessageQueueTemplate queue)
{
    public void Send(Order order) => queue.ConvertAndSend(order);

    public void SendUrgent(Order order) => queue.ConvertAndSend(order, message =>
    {
        message.Label = "urgent";
        return message;
    });
}
```
<!-- endsnippet -->

The second method changes the message before it is sent. `Priority` has no effect in a transactional queue.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: msmq-send-code title="OrderQueueConfiguration.cs" {7,14} -->
```csharp title="OrderQueueConfiguration.cs" {7,14}
[Configuration]
public class OrderQueueConfiguration
{
    [ObjectDef]
    public virtual MessageQueueFactoryObject OrderQueue() => new() { Path = @".\Private$\shop.orders" };

    [ObjectDef, Scope(ObjectScope.Prototype)]
    public virtual IMessageConverter OrderConverter()
        => new XmlMessageConverter { TargetTypes = [typeof(Order)] };

    [ObjectDef]
    public virtual MessageQueueTemplate OrderTemplate() => new()
    {
        DefaultMessageQueueObjectName = "OrderQueue",
        MessageConverterObjectName = "OrderConverter"
    };

    [ObjectDef]
    public virtual OrderSender OrderSender() => new(OrderTemplate());
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: msmq-send-xml title="objects.xml" {5,13} -->
```xml title="objects.xml" {5,13}
<object id="OrderQueue" type="Spring.Messaging.Support.MessageQueueFactoryObject, Spring.Messaging">
  <property name="Path" value=".\Private$\shop.orders" />
</object>

<object id="OrderConverter" singleton="false"
        type="Spring.Messaging.Support.Converters.XmlMessageConverter, Spring.Messaging">
  <property name="TargetTypes">
    <list><value>Shop.Msmq.Order, Shop</value></list>
  </property>
</object>

<object id="OrderTemplate" type="Spring.Messaging.Core.MessageQueueTemplate, Spring.Messaging">
  <property name="DefaultMessageQueueObjectName" value="OrderQueue" />
  <property name="MessageConverterObjectName" value="OrderConverter" />
</object>

<object id="orderSender" type="Shop.Msmq.OrderSender, Shop">
  <constructor-arg ref="OrderTemplate" />
</object>
```
<!-- endsnippet -->

:::

::::

- `DefaultMessageQueueObjectName` and `MessageConverterObjectName` take the names of objects, not the objects.
- `TargetTypes` lists the classes that the messages can contain. In XML, it needs the `<list>`. Without a converter, sending an `Order` works, but the receiver can read only text and fails.
- A converter serves one thread, so it isn't a singleton.
- For a queue that is transactional, the template sends in a transaction: in the current one of a `MessageQueueTransactionManager` or a `TransactionScope`, otherwise in one for this message.
- For a queue on another computer, set `RemoteQueue` and `RemoteQueueIsTransactional` on the `MessageQueueFactoryObject`. MSMQ doesn't tell over the network whether a queue is transactional.

`ReceiveAndConvert()` of the template gets a single message. It waits forever, unless you set `ReceiveTimeout`. After that time, it throws a `MessageQueueException`.

It takes the message out at once, also inside a transaction. If your code fails afterwards, the message is lost. Use a listener container for messages that matter.

## Receive

The handler is a class of your own:

<!-- snippet: msmq-handler title="OrderHandler.cs" -->
```csharp title="OrderHandler.cs"
public class OrderHandler
{
    public void Handle(Order order) => Console.WriteLine($"{order.Id}: {order.Product}");
}
```
<!-- endsnippet -->

A listener container waits for messages on threads of its own, and calls the handler for each:

<!-- snippet: msmq-receive-xml title="objects.xml" {2,10,17} -->
```xml title="objects.xml" {2,10,17}
<object id="orderListener"
        type="Spring.Messaging.Listener.TransactionalMessageListenerContainer, Spring.Messaging">
  <property name="MessageQueueObjectName" value="OrderQueue" />
  <property name="PlatformTransactionManager">
    <object type="Spring.Messaging.Core.MessageQueueTransactionManager, Spring.Messaging" />
  </property>
  <property name="MessageListener">
    <object type="Spring.Messaging.Listener.MessageListenerAdapter, Spring.Messaging">
      <property name="HandlerObject" ref="orderHandler" />
      <property name="DefaultHandlerMethod" value="Handle" />
      <property name="MessageConverterObjectName" value="OrderConverter" />
    </object>
  </property>
  <property name="MessageTransactionExceptionHandler">
    <object type="Spring.Messaging.Listener.SendToQueueExceptionHandler, Spring.Messaging">
      <property name="MessageQueueObjectName" value="FailedOrderQueue" />
      <property name="MaxRetry" value="3" />
    </object>
  </property>
</object>

<object id="orderHandler" type="Shop.Msmq.OrderHandler, Shop" />

<object id="FailedOrderQueue" type="Spring.Messaging.Support.MessageQueueFactoryObject, Spring.Messaging">
  <property name="Path" value=".\Private$\shop.failed-orders" />
</object>
```
<!-- endsnippet -->

- The type of the parameter chooses among methods of the same name, one for each class of message.
- What the method returns is sent to the response queue of the message, or to `DefaultResponseQueueName`. With neither, the handling fails.
- Don't write `async Task Handle(...)`. The adapter takes the task for an answer: the method runs four times, even when it succeeds, and the message ends in `FailedOrderQueue`.
- `MaxConcurrentListeners` is 1. With more, several threads call the same handler at once, so it must be thread-safe, and the order of the messages is lost.
- It starts and stops with the container of Spring.NET.

| Listener container | When is the message gone? |
|---|---|
| `TransactionalMessageListenerContainer` | When the handler has succeeded. The queue must be transactional |
| `NonTransactionalMessageListenerContainer` | Before the handler runs. If it fails, the message is lost |
| `DistributedTxMessageListenerContainer` | Together with the changes in a database. It needs MSDTC |

## When the handler fails

With the configuration above, the message returns to the queue and is delivered again. After three more attempts it goes to `FailedOrderQueue`. There is no pause between them: all four can be over in a few milliseconds. When the database is away for a moment, all waiting messages end there, so plan how to send them again.

:::danger[What loses messages]
- The queue for failed messages must exist and be transactional. If it can't take the message, the message is dropped, with an error in the log.
- `NonTransactionalMessageListenerContainer` hides the exception. Set its `ExceptionHandler`, or you never hear of it.
- Inside a `TransactionScope`, also that of `TxScopeTransactionManager`, a message to a queue that isn't transactional disappears without an error. Use a transactional queue. Such a send needs MSDTC.
:::

- Without `MessageTransactionExceptionHandler`, a message that always fails is delivered again and again, without a pause.
- The attempts are counted in memory. After a restart, the count begins again.

## Together with a database

Keep `MessageQueueTransactionManager` in the listener container, and let the handler run in a [transaction](../data/transactions.md) of the database. The database commits first. If the process ends before the message is removed, the message comes again: the handler must notice that it has done this order.

For `[Transaction]`, give `OrderHandler` an interface that contains `Handle`. Without one, the attribute does nothing here, [without an error](../data/transactions.md#where-the-attribute-works).

Don't give the listener container the transaction manager of the database instead. It then removes the message before the database commits, and loses it when the commit fails.

`DistributedTxMessageListenerContainer` avoids both, with a `TxScopeTransactionManager` and MSDTC. Its handler for failures is `SendToQueueDistributedTransactionExceptionHandler`.

The other direction has the same gap: a message that you send inside a database transaction leaves at once, and stays when the database rolls back. Send it after the commit, or use `TxScopeTransactionManager` with MSDTC and a transactional queue.

The example [Spring.MsmqQuickStart](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.MsmqQuickStart) has a client and a server.

## The way out

Modern .NET has no `System.Messaging`, and [`Spring.Messaging` is not tested there](../upgrade/what-differs.md#msmq). Move to another broker, for example [ActiveMQ with NMS](../integration/index.md). It has a template and a listener container too, so your handler class can stay. The configuration is new.
