---
title: Receive messages with NMS
description: Let a listener container call your handler for each message, without losing messages when it fails.
---

Define a `SimpleMessageListenerContainer` for the queue. It calls a method of your class for each message, on a thread of its own, as long as the Spring.NET container lives. The packages are the same as for [sending](send-messages.md).

## Handle each message

The handler is a class without any reference to NMS:

<!-- snippet: receive-messages-handler title="OrderHandler.cs" -->
```csharp title="OrderHandler.cs"
public class OrderHandler
{
    public void HandleMessage(string order) => Console.WriteLine($"Received {order}");
}
```
<!-- endsnippet -->

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: receive-messages-configuration title="ReceiverConfiguration.cs" {10,12} -->
```csharp title="ReceiverConfiguration.cs" {10,12}
[Configuration]
public class ReceiverConfiguration
{
    [ObjectDef]
    public virtual OrderHandler OrderHandler() => new();

    [ObjectDef]
    public virtual SimpleMessageListenerContainer OrderListener() => new()
    {
        ConnectionFactory = new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"),
        DestinationName = "orders",
        SessionTransacted = true,
        MessageListener = new MessageListenerAdapter(OrderHandler())
    };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: receive-messages-xml title="objects.xml" {7,10} -->
```xml title="objects.xml" {7,10}
<objects xmlns="http://www.springframework.net"
         xmlns:nms="http://www.springframework.net/nms">

  <object id="orderHandler" type="Shop.Nms.OrderHandler, Shop" />

  <object id="listenerConnections" type="Apache.NMS.ActiveMQ.ConnectionFactory, Apache.NMS.ActiveMQ">
    <constructor-arg index="0" value="activemq:failover:(tcp://localhost:61616)" />
  </object>

  <nms:listener-container connection-factory="listenerConnections" acknowledge="transacted">
    <nms:listener ref="orderHandler" method="HandleMessage" destination="orders" />
  </nms:listener-container>

</objects>
```
<!-- endsnippet -->

:::

::::

Three things in it matter:

- **`SessionTransacted = true`** (in XML, `acknowledge="transacted"`): a message leaves the queue when your method returns. Without it, a message is gone even if your method fails.
- **A connection factory of its own**, not the `CachingConnectionFactory` of your templates. That one goes on receiving after the listener container has stopped, and these messages can get lost.
- **`failover:` in the address**: the client connects again after the broker was down. With a plain `tcp:` address, the listener container stays silent from then on.

The method is called `HandleMessage`, unless you set `DefaultHandlerMethod` on the adapter. Its parameter is what the [converter](message-converters.md) makes of the message. For several types of messages, write an overload for each.

Messages come in as soon as the listener container is created, which can be before other objects are ready. To begin later, set `AutoStartup = false` and call `Start()`.

## When the handler fails

The exception is [logged](../container/logging.md) as a warning, and ActiveMQ delivers the message again: up to six more times, about a second apart. Later messages wait meanwhile. After that, the message goes to the queue `ActiveMQ.DLQ`, where you can look at it. To change the number, set `RedeliveryPolicy.MaximumRedeliveries` on the ActiveMQ connection factory.

A message can therefore reach your method more than once. Make sure that this does no harm, for example by storing the id of the order.

:::danger[No asynchronous handlers]
Don't write `async Task HandleMessage(...)`. The adapter takes the task for an answer, and can't send it. Your method then runs seven times for each message, even when it succeeds, and the message ends in `ActiveMQ.DLQ`. Wait for the work in a synchronous method instead: `Upload(order).GetAwaiter().GetResult()`.
:::

## Handle several messages at once

Set `ConcurrentConsumers = 4` (in XML, `concurrency="4"`) for up to four messages at a time. Your handler must then be thread-safe, and the messages are no longer handled in their order.

By default, the first consumer fetches up to 1,000 waiting messages for itself. To share those too, add `?nms.prefetchPolicy.queuePrefetch=1` to the end of the address.

Use this for queues only: on a topic, each message would be handled four times.

## Select messages

With `MessageSelector = "priority = 'high'"`, the listener container takes only the messages that were sent with this [property](send-messages.md). The others stay in the queue.

## Answer a message

What your method returns is sent to the queue that the sender named in `NMSReplyTo`, with the same `NMSCorrelationID`. The sender must set that one itself; otherwise, the answer has none. For messages without `NMSReplyTo`, set `DefaultResponseQueueName` on the adapter; with neither, the handling fails.

## Listen to a topic

With `PubSubDomain = true`, the destination is a topic. A subscriber misses what is sent while it isn't connected, unless its subscription is durable:

<!-- snippet: receive-messages-durable title="TopicConfiguration.cs" -->
```csharp title="TopicConfiguration.cs"
[ObjectDef]
public virtual SimpleMessageListenerContainer PriceListener() => new()
{
    ConnectionFactory = new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"),
    DestinationName = "prices",
    PubSubDomain = true,
    SubscriptionDurable = true,
    SubscriptionName = "price-list",
    ClientId = "shop-1", // one for each process
    SessionTransacted = true,
    MessageListener = new MessageListenerAdapter(OrderHandler())
};
```
<!-- endsnippet -->

The broker knows the subscriber by `ClientId` and `SubscriptionName`, so keep both the same between restarts.

In XML, set `destination-type="topic"` on the `<nms:listener-container>`. For a durable subscription, set `destination-type="durableTopic"` and `client-id` there, and `subscription` on the `<nms:listener>`.

## Fetch one message yourself

<!-- snippet: receive-messages-template -->
```csharp
// connections: the Apache.NMS.ActiveMQ.ConnectionFactory itself
public static object Receive(IConnectionFactory connections)
{
    var template = new NmsTemplate(connections)
    {
        ReceiveTimeout = 1000 // milliseconds
    };
    return template.ReceiveAndConvert("orders"); // null if none has come by then
}
```
<!-- endsnippet -->

:::caution[Set the timeout]
Without `ReceiveTimeout`, the call waits forever.
:::

Don't use the `CachingConnectionFactory` of your other templates here: it stays connected to the queue after the call, and takes messages away from your listeners.

The message has left the queue when the call returns, so it is lost if your code fails after that.
