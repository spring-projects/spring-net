using Apache.NMS;
using Spring.Context.Attributes;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Listener;
using Spring.Messaging.Nms.Listener.Adapter;

namespace Shop.Nms;

// Compiled only: running it takes a broker, which Spring.Messaging.Nms.Integration.Tests has.
public class OrderHandler
{
    public void HandleMessage(string text) => Console.WriteLine($"received {text}");
}

public class OrderSender(NmsTemplate template, NmsTemplateAsync asyncTemplate)
{
    public void Send(string order) => template.ConvertAndSend(order);

    public Task SendAsync(string order) => asyncTemplate.ConvertAndSend(order);
}

[Configuration]
public class NmsConfiguration
{
    [ObjectDef]
    public virtual IConnectionFactory ConnectionFactory() =>
        new CachingConnectionFactory(new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:tcp://localhost:61616"));

    [ObjectDef]
    public virtual NmsTemplate Template() => new(ConnectionFactory()) { DefaultDestinationName = "orders" };

    [ObjectDef]
    public virtual NmsTemplateAsync AsyncTemplate() => new(ConnectionFactory()) { DefaultDestinationName = "orders" };

    [ObjectDef]
    public virtual OrderHandler Handler() => new();

    [ObjectDef]
    public virtual SimpleMessageListenerContainer Listener() => new()
    {
        ConnectionFactory = ConnectionFactory(),
        DestinationName = "orders",
        MessageListener = new MessageListenerAdapter(Handler())
    };
}
