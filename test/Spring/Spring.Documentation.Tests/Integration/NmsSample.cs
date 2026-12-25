using System.Data;
using System.Text.Json;
using Apache.NMS;
using Spring.Context.Attributes;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Listener;
using Spring.Messaging.Nms.Listener.Adapter;
using Spring.Messaging.Nms.Support.Converter;
using Spring.Transaction;
using Spring.Transaction.Interceptor;
using Spring.Transaction.Support;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

// Compiled only: running it takes a broker, which Spring.Messaging.Nms.Integration.Tests has.
namespace Shop.Nms;

#region send-messages-sender
public class OrderSender(NmsTemplate template)
{
    public void Send(string order) => template.ConvertAndSend(order);
}
#endregion

#region send-messages-configuration
[Configuration]
public class SenderConfiguration
{
    [ObjectDef]
    public virtual IConnectionFactory ConnectionFactory() => new CachingConnectionFactory(
        new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"));

    [ObjectDef]
    public virtual NmsTemplate Template() => new(ConnectionFactory())
    {
        DefaultDestinationName = "orders"
    };

    [ObjectDef]
    public virtual OrderSender OrderSender() => new(Template());
}
#endregion

public class UrgentOrderSender(NmsTemplate template)
{
    public void Send(string order)
    {
        #region send-messages-properties
        template.ConvertAndSendWithDelegate("orders", order, message =>
        {
            message.Properties["priority"] = "high";
            return message;
        });
        #endregion
    }
}

#region send-messages-async
public class AsyncOrderSender(NmsTemplateAsync template)
{
    public Task Send(string order) => template.ConvertAndSend("orders", order);
}
#endregion

#region receive-messages-handler
public class OrderHandler
{
    public void HandleMessage(string order) => Console.WriteLine($"Received {order}");
}
#endregion

#region receive-messages-configuration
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
#endregion

public class OneOrder
{
    #region receive-messages-template
    // connections: the Apache.NMS.ActiveMQ.ConnectionFactory itself
    public static object Receive(IConnectionFactory connections)
    {
        var template = new NmsTemplate(connections)
        {
            ReceiveTimeout = 1000 // milliseconds
        };
        return template.ReceiveAndConvert("orders"); // null if none has come by then
    }
    #endregion
}

[Configuration]
public class TopicConfiguration
{
    [ObjectDef]
    public virtual OrderHandler OrderHandler() => new();

    #region receive-messages-durable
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
    #endregion
}

public class OrderPlaced
{
    public string Id { get; set; }
    public decimal Total { get; set; }
}

#region message-converters-json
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
#endregion

public static class XmlMessages
{
    public static IMessageConverter Converter() =>
        #region message-converters-xml
        new XmlMessageConverter
        {
            TypeMapper = new TypeMapper { DefaultNamespace = "Shop.Nms", DefaultAssemblyName = "Shop" }
        };
        #endregion
}

public class OrderPlacedHandler
{
    public void HandleMessage(OrderPlaced order) => Console.WriteLine($"Received {order.Id}: {order.Total}");
}

[Configuration]
public class ConverterConfiguration
{
    [ObjectDef]
    public virtual IConnectionFactory ConnectionFactory() => new CachingConnectionFactory(
        new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"));

    #region message-converters-configuration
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
    #endregion
}

public interface IOrders
{
    void Place(string order);
}

public class Orders(AdoTemplate ado, NmsTemplate template) : IOrders
{
    #region messaging-transactions-database
    [Transaction]
    public void Place(string order)
    {
        ado.ExecuteNonQuery(CommandType.Text, "insert into orders(name) values (:name)",
            "name", DbType.String, 50, order);
        template.ConvertAndSend("orders", order); // leaves after the commit
    }
    #endregion
}

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class DatabaseConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=nms.db";
        return provider;
    }

    [ObjectDef]
    public virtual IConnectionFactory ConnectionFactory() => new CachingConnectionFactory(
        new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"));

    #region messaging-transactions-configuration
    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new AdoPlatformTransactionManager(DbProvider())
        {
            TransactionSynchronization = TransactionSynchronizationState.Always
        };

    [ObjectDef]
    public virtual NmsTemplate Template() => new(ConnectionFactory()) { SessionTransacted = true };
    #endregion

    [ObjectDef]
    public virtual AdoTemplate AdoTemplate() => new(DbProvider());

    [ObjectDef]
    public virtual IOrders Orders() => new Orders(AdoTemplate(), Template());
}

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class SeveralMessagesConfiguration
{
    [ObjectDef]
    public virtual IConnectionFactory ConnectionFactory() => new CachingConnectionFactory(
        new Apache.NMS.ActiveMQ.ConnectionFactory("activemq:failover:(tcp://localhost:61616)"));

    [ObjectDef]
    public virtual NmsTemplate Template() => new(ConnectionFactory());

    #region messaging-transactions-manager
    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new NmsTransactionManager(ConnectionFactory());
    #endregion
}
