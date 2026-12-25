using Apache.NMS.ActiveMQ;
using Apache.NMS.ActiveMQ.Commands;
using NUnit.Framework;
using Shop.Nms;
using Spring.Context.Support;
using Spring.Data.Core;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Listener;
using Spring.Messaging.Nms.Support.Converter;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;
using Spring.Transaction.Support;

namespace Shop.Tests;

// What can be checked without a broker.
public class NmsTests
{
    [Test]
    public void SenderInCode()
    {
        using var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(SenderConfiguration));
        context.Refresh(); // connects with the first message

        Assert.That(context.GetObject<OrderSender>(), Is.Not.Null);
    }

    [Test]
    public void Xml()
    {
        var factory = new DefaultListableObjectFactory();
        var reader = new XmlObjectDefinitionReader(factory);
        reader.LoadObjectDefinitions("file://Integration/nms.xml");
        reader.LoadObjectDefinitions("file://Integration/nms-listener.xml");

        Assert.That(factory.GetObject<OrderSender>(), Is.Not.Null);
        Assert.That(factory.GetObject<NmsTemplate>().ConnectionFactory, Is.TypeOf<CachingConnectionFactory>());
        // Creating the listener container would connect.
        Assert.That(factory.GetObjectNamesForType(typeof(SimpleMessageListenerContainer)), Has.Count.EqualTo(1));
    }

    // With this value Receive() waits without end.
    [Test]
    public void NoTimeoutByDefault() =>
        Assert.That(new NmsTemplate().ReceiveTimeout, Is.EqualTo(NmsTemplate.RECEIVE_TIMEOUT_NO_WAIT));

    // So many waiting messages go to one consumer in advance.
    [Test]
    public void Prefetch()
    {
        const string address = "activemq:failover:(tcp://localhost:61616)";

        Assert.That(new ConnectionFactory(address).PrefetchPolicy.QueuePrefetch, Is.EqualTo(1000));
        Assert.That(new ConnectionFactory(address + "?nms.prefetchPolicy.queuePrefetch=1").PrefetchPolicy.QueuePrefetch, Is.EqualTo(1));
    }

    [Test]
    public void Json()
    {
        var converter = new JsonMessageConverter();
        var message = new ActiveMQTextMessage("""{"Id":"o-1","Total":12.5}""") { NMSType = "OrderPlaced" };

        Assert.That(((OrderPlaced) converter.FromMessage(message)).Total, Is.EqualTo(12.5m));

        message.NMSType = "Other";
        Assert.That(() => converter.FromMessage(message), Throws.TypeOf<MessageConversionException>());
    }

    // XmlMessageConverter sends the class name without its namespace.
    [Test]
    public void TypeIds()
    {
        var mapper = new TypeMapper();
        Assert.That(mapper.FromType(typeof(OrderPlaced)), Is.EqualTo("OrderPlaced"));
        Assert.That(() => mapper.ToType("OrderPlaced"), Throws.TypeOf<TypeLoadException>());

        var message = new ActiveMQTextMessage("<OrderPlaced><Id>o-1</Id><Total>12.5</Total></OrderPlaced>");
        message.Properties["__TypeId__"] = "OrderPlaced";
        Assert.That(((OrderPlaced) XmlMessages.Converter().FromMessage(message)).Total, Is.EqualTo(12.5m));
    }

    [Test]
    public void SynchronizationIsOffByDefault() =>
        Assert.That(new AdoPlatformTransactionManager().TransactionSynchronization,
            Is.EqualTo(TransactionSynchronizationState.Never));
}
