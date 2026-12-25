using System.Messaging;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Core.TypeResolution;
using Spring.Messaging.Core;
using Spring.Messaging.Support;
using Spring.Messaging.Support.Converters;
using Spring.Objects;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Shop.Msmq
{
    public class Order
    {
        public int Id { get; set; }
        public string Product { get; set; }
    }

    #region msmq-sender
    public class OrderSender(MessageQueueTemplate queue)
    {
        public void Send(Order order) => queue.ConvertAndSend(order);

        public void SendUrgent(Order order) => queue.ConvertAndSend(order, message =>
        {
            message.Label = "urgent";
            return message;
        });
    }
    #endregion

    #region msmq-handler
    public class OrderHandler
    {
        public void Handle(Order order) => Console.WriteLine($"{order.Id}: {order.Product}");
    }
    #endregion

    #region msmq-send-code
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
    #endregion
}

namespace Shop.Tests
{
    // Sending and receiving needs MSMQ. This checks the names in the configuration.
    public class MsmqSamples
    {
        [Test]
        public void DefinitionsNameExistingTypesAndProperties()
        {
            using var factory = new XmlObjectFactory(new FileSystemResource("NetFramework/msmq.xml"));

            Check(factory.GetObjectDefinitionNames().Select(name => (AbstractObjectDefinition) factory.GetObjectDefinition(name)));
            Assert.That(((XmlMessageConverter) factory.GetObject("OrderConverter")).TargetTypes, Is.EqualTo(new[] { typeof(Shop.Msmq.Order) }));
        }

        private static void Check(IEnumerable<AbstractObjectDefinition> definitions)
        {
            foreach (var definition in definitions)
            {
                var type = definition.HasObjectType ? definition.ObjectType : TypeResolutionUtils.ResolveType(definition.ObjectTypeName);
                foreach (PropertyValue property in definition.PropertyValues)
                {
                    Assert.That(type.GetProperty(property.Name)?.CanWrite, Is.True, $"{type}.{property.Name}");
                }

                Check(definition.PropertyValues.PropertyValues.Select(x => x.Value).OfType<ObjectDefinitionHolder>().Select(x => (AbstractObjectDefinition) x.ObjectDefinition));
            }
        }
    }
}
