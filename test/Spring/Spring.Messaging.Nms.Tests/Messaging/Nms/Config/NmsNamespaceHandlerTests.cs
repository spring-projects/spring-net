/*
 * Copyright � 2002-2011 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using Apache.NMS;
using FakeItEasy;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Listener;
using Spring.Objects;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Spring.Messaging.Nms.Config;

/// <summary>
/// This class contains tests for
/// </summary>
/// <author>Mark Pollack</author>
/// <version>$Id:$</version>
[TestFixture]
public class NmsNamespaceHandlerTests
{
    private static string DEFAULT_CONNECTION_FACTORY = "ConnectionFactory";
    private static string EXPLICIT_CONNECTION_FACTORY = "testConnectionFactory";
    private IApplicationContext ctx;

    [SetUp]
    public void Setup()
    {
        // WELLKNOWN
        //NamespaceParserRegistry.RegisterParser(typeof(NmsNamespaceParser));
        ctx = new XmlApplicationContext(ReadOnlyXmlTestResource.GetFilePath("NmsNamespaceHandlerTests.xml", GetType()));
    }

    [TearDown]
    public void TearDown()
    {
        ctx?.Dispose();
    }

    [Test]
    public void Registered()
    {
        Assert.That(NamespaceParserRegistry.GetParser("http://www.springframework.net/nms"), Is.Not.Null);
    }

    [Test]
    public void ObjectsCreated()
    {
        var containers = ctx.GetObjects<SimpleMessageListenerContainer>();
        Assert.That(containers.Count, Is.EqualTo(3));
    }

    [Test]
    public void ContainerConfiguration()
    {
        var containers = ctx.GetObjects<SimpleMessageListenerContainer>();
        IConnectionFactory defaultConnectionFactory = (IConnectionFactory) ctx.GetObject(DEFAULT_CONNECTION_FACTORY);
        IConnectionFactory explicitConnectionFactory = (IConnectionFactory) ctx.GetObject(EXPLICIT_CONNECTION_FACTORY);

        int defaultConnectionFactoryCount = 0;
        int explicitConnectionFactoryCount = 0;
        foreach (KeyValuePair<string, SimpleMessageListenerContainer> dictionaryEntry in containers)
        {
            SimpleMessageListenerContainer container = dictionaryEntry.Value;
            if (container.ConnectionFactory.Equals(defaultConnectionFactory))
            {
                defaultConnectionFactoryCount++;
            }
            else if (container.ConnectionFactory.Equals(explicitConnectionFactory))
            {
                explicitConnectionFactoryCount++;
            }
        }

        Assert.That(defaultConnectionFactoryCount, Is.EqualTo(1), "1 container should have the default connectionFactory");
        Assert.That(explicitConnectionFactoryCount, Is.EqualTo(2), "2 containers should have the explicit connectionFactory");
    }

    [Test]
    public void Listeners()
    {
        TestObject testObject1 = (TestObject) ctx.GetObject("testObject1");
        TestObject testObject2 = (TestObject) ctx.GetObject("testObject2");
        TestMessageListener testObject3 = (TestMessageListener) ctx.GetObject("testObject3");

        Assert.That(testObject1.Name, Is.Null);
        Assert.That(testObject2.Name, Is.Null);
        Assert.That(testObject3.Message, Is.Null);

        ITextMessage message1 = A.Fake<ITextMessage>();
        A.CallTo(() => message1.Text).Returns("Test1");

        IMessageListener listener1 = GetListener("listener1");
        listener1.OnMessage(message1);
        Assert.That(testObject1.Name, Is.EqualTo("Test1"));

        ITextMessage message2 = A.Fake<ITextMessage>();
        A.CallTo(() => message2.Text).Returns("Test1");

        IMessageListener listener2 = GetListener("listener2");
        listener2.OnMessage(message2);
        A.CallTo(() => message2.Text).MustHaveHappened();

        ITextMessage message3 = A.Fake<ITextMessage>();

        //Default naming strategy is to use full type name + # + number
        string className = typeof(SimpleMessageListenerContainer).FullName;
        string targetName = className + ObjectDefinitionReaderUtils.GENERATED_OBJECT_NAME_SEPARATOR + "0";
        IMessageListener listener3 = GetListener(targetName);
        listener3.OnMessage(message3);
        Assert.That(testObject3.Message, Is.SameAs(message3));
    }

    [TestCase("", "HandleMessage")]
    [TestCase("method='Handle'", "Handle")]
    public void MethodOfTheHandler(string listenerAttributes, string method)
    {
        TextHandler handler = new TextHandler();
        using SimpleMessageListenerContainer container = CreateContainer(A.Fake<ISession>(), "", listenerAttributes, handler);

        ITextMessage message = A.Fake<ITextMessage>();
        A.CallTo(() => message.Text).Returns("order 1");
        ((IMessageListener) container.MessageListener).OnMessage(message);

        Assert.That(handler.Calls, Is.EqualTo(new[] { method + " order 1" }));
    }

    [Test]
    public void SubscriptionIsTheNameOfTheDurableConsumer()
    {
        ISession session = A.Fake<ISession>();
        ITopic topic = A.Fake<ITopic>();
        A.CallTo(() => session.GetTopic("testDestination")).Returns(topic);

        using SimpleMessageListenerContainer container = CreateContainer(session, "destination-type='durableTopic'", "subscription='price-list'");

        Assert.That(container.SubscriptionName, Is.EqualTo("price-list"));
        A.CallTo(() => session.CreateDurableConsumer(topic, "price-list", null, false)).MustHaveHappenedOnceExactly();
    }

    [TestCase("", "", false)]
    [TestCase("", "pubsub-domain='true'", true)]
    [TestCase("destination-type='queue'", "", false)]
    [TestCase("destination-type='queue'", "pubsub-domain='true'", true)]
    [TestCase("destination-type='topic'", "", true)]
    [TestCase("destination-type='topic'", "pubsub-domain='true'", true)]
    [TestCase("destination-type='topic'", "pubsub-domain='false'", false)]
    [TestCase("destination-type='durableTopic'", "", true)]
    public void DestinationIsATopic(string containerAttributes, string listenerAttributes, bool topic)
    {
        ISession session = A.Fake<ISession>();

        using SimpleMessageListenerContainer container = CreateContainer(session, containerAttributes, listenerAttributes);

        Assert.That(container.PubSubDomain, Is.EqualTo(topic));
        A.CallTo(() => session.GetTopic("testDestination")).MustHaveHappened(topic ? 1 : 0, Times.Exactly);
        A.CallTo(() => session.GetQueue("testDestination")).MustHaveHappened(topic ? 0 : 1, Times.Exactly);
    }

    [Test]
    public void DurableSubscriptionOfAQueueIsRefused()
    {
        Assert.That(() => CreateContainer(A.Fake<ISession>(), "destination-type='durableTopic'", "pubsub-domain='false'"),
            Throws.TypeOf<ObjectCreationException>().With.InnerException.Message.Contains("A durable subscription requires a topic"));
    }

    private static SimpleMessageListenerContainer CreateContainer(ISession session, string containerAttributes, string listenerAttributes, object handler = null)
    {
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(connection).WithReturnType<ISession>().Returns(session);
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterSingleton(DEFAULT_CONNECTION_FACTORY, connectionFactory);
        factory.RegisterSingleton("handler", handler ?? new TextHandler());
        new XmlObjectDefinitionReader(factory).LoadObjectDefinitions(new StringResource(
            $"""
             <objects xmlns="http://www.springframework.net" xmlns:nms="http://www.springframework.net/nms">
               <nms:listener-container {containerAttributes}>
                 <nms:listener id="listener" destination="testDestination" ref="handler" {listenerAttributes} />
               </nms:listener-container>
             </objects>
             """));
        return (SimpleMessageListenerContainer) factory.GetObject("listener");
    }

    private IMessageListener GetListener(string containerObjectName)
    {
        SimpleMessageListenerContainer container =
            (SimpleMessageListenerContainer) ctx.GetObject(containerObjectName);
        return (IMessageListener) container.MessageListener;
    }

    public class TextHandler
    {
        public List<string> Calls { get; } = new List<string>();

        public void HandleMessage(string text) => Calls.Add("HandleMessage " + text);

        public void Handle(string text) => Calls.Add("Handle " + text);
    }
}
