---
title: Convert messages
description: Send and receive objects of your own classes with NMS, as JSON or XML.
---

Give the template and the listener a message converter. Without one, they send and receive these:

| Object | Message |
|---|---|
| `string` | Text |
| `byte[]` | Bytes |
| `IDictionary` with string keys and simple values, but no `decimal` | Map |

Any other object fails, with a `MessageConversionException` or an `NMSException`. On .NET Framework, `[Serializable]` classes work too, but then only .NET Framework can read them.

## Send JSON

There is no converter for JSON in the package. Write one:

<!-- snippet: message-converters-json title="JsonMessageConverter.cs" -->
```csharp title="JsonMessageConverter.cs"
public class JsonMessageConverter : IMessageConverter
{
    public IMessage ToMessage(object value, ISession session)
    {
        var message = session.CreateTextMessage(JsonSerializer.Serialize(value));
        message.NMSType = value.GetType().Name;
        return message;
    }

    public object FromMessage(IMessage message) => message.NMSType switch
    {
        nameof(OrderPlaced) => JsonSerializer.Deserialize<OrderPlaced>(((ITextMessage) message).Text),
        _ => throw new MessageConversionException($"Unknown message type '{message.NMSType}'")
    };
}
```
<!-- endsnippet -->

List each class that you accept, as here. A sender should never be able to name the type that your application creates.

Set it on both sides:

<!-- snippet: message-converters-configuration title="ShopConfiguration.cs" -->
```csharp title="ShopConfiguration.cs"
[ObjectDef]
public virtual NmsTemplate Template() => new(ConnectionFactory())
{
    MessageConverter = new JsonMessageConverter()
};

[ObjectDef]
public virtual MessageListenerAdapter Listener() => new(new OrderPlacedHandler())
{
    MessageConverter = new JsonMessageConverter()
};
```
<!-- endsnippet -->

Then set `MessageListener = Listener()` on the [listener container](receive-messages.md).

## Send XML

`XmlMessageConverter` is in the package and uses the `XmlSerializer` of .NET. It sends the name of the class along, without its namespace. Tell the receiver where to look for it:

<!-- snippet: message-converters-xml -->
```csharp
new XmlMessageConverter
{
    TypeMapper = new TypeMapper { DefaultNamespace = "Shop.Nms", DefaultAssemblyName = "Shop" }
};
```
<!-- endsnippet -->

If the receiver can't read a message, this counts as a [failure of the handler](receive-messages.md).
