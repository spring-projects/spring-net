---
title: Send messages with NMS
description: Send to an ActiveMQ queue or topic with NmsTemplate, also in asynchronous methods, and know what happens when the broker is down.
---

Call `ConvertAndSend` of an `NmsTemplate`: it makes a message from your object and sends it. NMS is the .NET messaging API of Apache. This page uses the broker [ActiveMQ](https://activemq.apache.org/).

Add the packages `Spring.Messaging.Nms` and `Apache.NMS.ActiveMQ`.

## Send to a queue

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#send-messages-sender[OrderSender.cs]

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#send-messages-configuration[SenderConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Integration/nms.xml#send-messages-xml[objects.xml]

:::

::::

- `CachingConnectionFactory` keeps one connection open for all messages. Without it, the template connects anew for each one.
- The connection is opened with the first message, not when the container starts.
- For another queue, name it in the call: `template.ConvertAndSend("returns", order)`. ActiveMQ creates a queue when it is first used.
- If the broker asks for a user, set `UserName` and `Password` on the `Apache.NMS.ActiveMQ.ConnectionFactory`.

You can send a `string`, a `byte[]` or a dictionary. For your own classes, [set a converter](message-converters.md).

## Send in an asynchronous method

`NmsTemplateAsync` has the same properties and methods, and returns tasks:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#send-messages-async[AsyncOrderSender.cs]

## Send to a topic

A message in a queue goes to one receiver; a message to a topic goes to every subscriber. For topics, define a second template with `PubSubDomain = true`. It takes each name for the name of a topic.

## Add a property to a message

A receiver can [select messages](receive-messages.md) by their properties:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#send-messages-properties

## Let messages expire

Messages are persistent, which means that they survive a restart of the broker, and they don't expire. To change this, set `TimeToLive`, `Persistent` or `Priority` on the template, together with `ExplicitQosEnabled = true`. Without that one, the template ignores the others.

## When the broker is down

It depends on the address:

| Address | What a call does | When the broker is back |
|---|---|---|
| `activemq:failover:(tcp://localhost:61616)` | Waits, without a limit | It sends the message |
| The same with `?transport.timeout=5000&nms.requestTimeout=5000` at the end | Waits some seconds, then throws an `NMSException` | The next call works |
| `activemq:tcp://localhost:61616` | Throws an `NMSException` | The next call works |

After a call without an exception, the broker has the message, with two exceptions:

- With `Persistent = false`, the call doesn't wait for the broker.
- In a [transaction](messaging-transactions.md), the message can be sent later, when the database has committed.

After an exception, the broker may have the message too, or get it later.
