---
title: A trading application over a message broker
description: A client sends orders to a server through ActiveMQ, and gets confirmations and prices back.
---

A client orders shares, and a server confirms the order. The server also sends a new price every ten seconds. They talk through the message broker ActiveMQ:

```mermaid title="Three destinations"
flowchart LR
  accDescr: The client sends orders to the queue APP.STOCK.REQUEST. The server answers on the queue APP.STOCK.JOE and publishes prices on the topic APP.STOCK.MARKETDATA.
  C[Client] -->|queue APP.STOCK.REQUEST| S[Server]
  S -->|queue APP.STOCK.JOE| C
  S -->|topic APP.STOCK.MARKETDATA| C
```

## Run it

You need Docker, and Windows for the client. Start the broker:

```sh
docker run -d --name spring-examples-mq -p 61616:61616 apache/activemq-classic:6.2.0
```

Wait until `docker logs spring-examples-mq` shows `Apache ActiveMQ 6.2.0 … started`. A server that starts earlier can fail with `The connection is already closed!`, or send no prices. Then start the server:

```sh
cd examples/Spring/Spring.NmsQuickStart/src/Spring/Spring.NmsQuickStart.Server
dotnet run
```

Then start the client in a second terminal:

```sh
cd examples/Spring/Spring.NmsQuickStart/src/Spring/Spring.NmsQuickStart.Client
dotnet run
```

Click **Send Trade Request**. The answer appears beside the button, and the prices in the list below:

```text
Confirmed. CSCO 27.6
CSCO 22.35
```

Start only one client. Two would share the queue `APP.STOCK.JOE`, and each would get only some of the answers.

## The client sends an order

<!-- snippet: nms-send title="NmsStockServiceGateway.cs" {5} -->
```csharp title="NmsStockServiceGateway.cs" {5}
public void Send(TradeRequest tradeRequest)
{
    NmsTemplate.ConvertAndSendWithDelegate(tradeRequest, delegate(IMessage message)
    {
        message.NMSReplyTo = defaultReplyToQueue;
        message.NMSCorrelationID = Guid.NewGuid().ToString();
        return message;
    });
}
```
<!-- endsnippet -->

`NmsTemplate` turns the object into a message, and the delegate adds where the answer should go. `Send` doesn't wait for it.

## The server answers

<!-- snippet: nms-handler title="StockAppHandler.cs" {1,17} -->
```csharp title="StockAppHandler.cs" {1,17}
public TradeResponse Handle(TradeRequest tradeRequest)
{
    TradeResponse tradeResponse;
    ArrayList errors = new ArrayList();
    if (creditCheckService.CanExecute(tradeRequest, errors))
    {
        tradeResponse = executionVenueService.ExecuteTradeRequest(tradeRequest);
    }
    else
    {
        tradeResponse = new TradeResponse();
        tradeResponse.Error = true;
        tradeResponse.ErrorMessage = StringUtils.ArrayToCommaDelimitedString(errors.ToArray());

    }
    tradingService.ProcessTrade(tradeRequest, tradeResponse);
    return tradeResponse;
}
```
<!-- endsnippet -->

This class knows nothing of messages, so you can test it without a broker. An adapter around it takes a message from the queue, calls `Handle` with the object in it, and sends the result to the queue that the client named.

## The client listens

The client has the same adapter around its own handler:

<!-- snippet: nms-root+nms-listeners+nms-adapter+nms-end title="Client/Config/Messaging.xml" {6,10-11} -->
```xml title="Client/Config/Messaging.xml" {6,10-11}
<objects xmlns="http://www.springframework.net"
         xmlns:nms="http://www.springframework.net/nms">

<nms:listener-container connection-factory="ConnectionFactory">
  <nms:listener ref="MessageListenerAdapter" destination="APP.STOCK.JOE" />
  <nms:listener ref="MessageListenerAdapter" destination="APP.STOCK.MARKETDATA" pubsub-domain="true"/>
</nms:listener-container>

<object id="MessageListenerAdapter" type="Spring.Messaging.Nms.Listener.Adapter.MessageListenerAdapter, Spring.Messaging.Nms">
  <property name="HandlerObject" ref="StockAppHandler"/>
  <property name="DefaultHandlerMethod" value="Handle"/>
  <!-- converts between messages and objects -->
  <property name="MessageConverter" ref="XmlMessageConverter"/>
</object>

</objects>
```
<!-- endsnippet -->

- The handler doesn't run on the thread of the window, so the form uses `Invoke` to change it.
- `pubsub-domain="true"` marks a topic. A topic gives every message to all listeners, a queue to only one.
- The handler has a method `Handle` for each type, and the adapter calls the one that fits: `TradeResponse` for an answer, `Hashtable` for a price.

`XmlMessageConverter` is a class of the example. It writes objects as XML, and the name of the type beside it. [Convert messages](../integration/message-converters.md) shows what Spring.NET has.

## In your application

- [Send messages](../integration/send-messages.md) and [receive them](../integration/receive-messages.md) with a lambda in place of the delegate, and constructors in place of properties.
- Decide what happens when a handler fails: [Messages and transactions](../integration/messaging-transactions.md).

`docker rm -f spring-examples-mq` removes the broker. The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.NmsQuickStart).
