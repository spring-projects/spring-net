---
title: Receive messages with NMS
description: Let a listener container call your handler for each message, without losing messages when it fails.
---

Define a `SimpleMessageListenerContainer` for the queue. It calls a method of your class for each message, on a thread of its own, as long as the Spring.NET container lives. The packages are the same as for [sending](send-messages.md).

## Handle each message

The handler is a class without any reference to NMS:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#receive-messages-handler[OrderHandler.cs]

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#receive-messages-configuration{10,12}[ReceiverConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Integration/nms-listener.xml#receive-messages-xml{7,10}[objects.xml]

:::

::::

Three things in it matter:

- **`SessionTransacted = true`** (in XML, `acknowledge="transacted"`): a message leaves the queue when your method returns. Without it, a message is gone even if your method fails.
- **The connection factory**: this one gives the listener container a connection of its own. It can also share one with your templates: give it their `CachingConnectionFactory`.
- **`failover:` in the address**: the client connects again after the broker was down. With a plain `tcp:` address, the listener container tries to connect again every 5 seconds for about 10 minutes and then gives up until you call `Start()`, while `failover:` goes on.

The method is called `HandleMessage`, unless you set `DefaultHandlerMethod` on the adapter. Its parameter is what the [converter](message-converters.md) makes of the message. For several types of messages, write an overload for each.

Messages come in as soon as the listener container is created, which can be before other objects are ready. To begin later, set `AutoStartup = false` and call `Start()`.

## Pause

`Stop()` waits until your handler has finished the messages it is working on. Later messages stay in the queue, where others can take them, or wait until you call `Start()`. The same happens when the listener container is disposed. Others on the same connection go on.

- Your handler can call `Stop()` or `Dispose()` itself. The call returns at once, and waits for no handler. The listener container can get another message before it has stopped.
- Your handler can stop another listener container, too. With ActiveMQ, this can hang if both share a connection and the factory closes it at that moment. To be safe, stop the other one on another thread, and don't wait for it in the handler.
- A [durable subscription](#listen-to-a-topic) to a topic keeps its messages, too. Any other subscription to a topic ends with `Stop()` if the connection is shared, and misses what is sent until `Start()`. With a connection of its own, it gets these messages after `Start()`, if the connection has held meanwhile.
- A temporary queue belongs to the connection, and keeps its messages as long as that one is open.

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

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#receive-messages-durable[TopicConfiguration.cs]

The broker knows the subscriber by `ClientId` and `SubscriptionName`, so keep both the same between restarts. If the listener container shares a `CachingConnectionFactory`, set `ClientId` on the factory instead, because a connection has only one. While the factory closes a connection, the broker refuses another with the same `ClientId`: a caller that asks the factory for a connection at that time gets an `InvalidClientIDException`.

In XML, set `destination-type="topic"` on the `<nms:listener-container>`. For a durable subscription, set `destination-type="durableTopic"` and `client-id` there, and `subscription` on the `<nms:listener>`.

## Fetch one message yourself

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#receive-messages-template

:::caution[Set the timeout]
Without `ReceiveTimeout`, the call waits forever.
:::

Don't use the `CachingConnectionFactory` of your other templates here: it stays connected to the queue after the call, and takes messages away from your listeners.

The message has left the queue when the call returns, so it is lost if your code fails after that.
