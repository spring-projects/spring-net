/*
 * Copyright © 2002-2011 the original author or authors.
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
using Spring.Messaging.Nms.Listener;
using Spring.Util;

namespace Spring.Messaging.Nms.Core;

/// <summary>
/// This class contains tests for SimpleMessageListenerContainer
/// </summary>
/// <author>Mark Pollack</author>
[TestFixture]
public class SimpleMessageListenerContainerTests
{
    private static string DESTINATION_NAME = "foo";
    // NUnit1032: a static destination shared by every test in the fixture; no single test owns it.
#pragma warning disable NUnit1032
    private static StubQueue QUEUE_DESTINATION = new StubQueue();
#pragma warning restore NUnit1032
    private static string EXCEPTION_MESSAGE = "This.Is.It";
    private SimpleMessageListenerContainer container;

    [SetUp]
    public void Setup()
    {
        container = new SimpleMessageListenerContainer();
    }

    [TearDown]
    public void TearDown()
    {
        container?.Dispose();
    }

    [Test]
    public void RegisteredExceptionListenerIsInvokedOnException()
    {
        SimpleMessageConsumer messageConsumer = new SimpleMessageConsumer();

        ISession session = A.Fake<ISession>();
        A.CallTo(() => session.GetQueue(DESTINATION_NAME)).Returns(QUEUE_DESTINATION);
        A.CallTo(() => session.CreateConsumer(QUEUE_DESTINATION, null)).Returns(messageConsumer);
        // an exception is thrown, so the rollback logic is being applied here...
        A.CallTo(() => session.Transacted).Returns(false);

        IConnection connection = A.Fake<IConnection>();
        connection.ExceptionListener += container.OnException;
        A.CallTo(() => connection.CreateSession(container.SessionAcknowledgeMode)).Returns(session);
        connection.Start();

        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);

        NMSException theException = new NMSException(EXCEPTION_MESSAGE);

        IExceptionListener exceptionListener = A.Fake<IExceptionListener>();
        exceptionListener.OnException(theException);

        IMessage message = A.Fake<IMessage>();

        container.ConnectionFactory = connectionFactory;
        container.DestinationName = DESTINATION_NAME;
        container.MessageListener = new BadSessionAwareMessageListener(theException);
        container.ExceptionListener = exceptionListener;
        container.AfterPropertiesSet();

        // manually trigger an Exception with the above bad MessageListener...
        messageConsumer.SendMessage(message);
    }

    [Test]
    public void RegisteredErrorHandlerIsInvokedOnException()
    {
        SimpleMessageConsumer messageConsumer = new SimpleMessageConsumer();

        ISession session = A.Fake<ISession>();
        A.CallTo((() => session.GetQueue(DESTINATION_NAME))).Returns(QUEUE_DESTINATION);
        A.CallTo((() => session.CreateConsumer(QUEUE_DESTINATION, null))).Returns(messageConsumer);
        // an exception is thrown, so the rollback logic is being applied here...
        A.CallTo((() => session.Transacted)).Returns(false);

        IConnection connection = A.Fake<IConnection>();
        connection.ExceptionListener += container.OnException;
        A.CallTo((() => connection.CreateSession(container.SessionAcknowledgeMode))).Returns(session);
        connection.Start();

        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        A.CallTo((() => connectionFactory.CreateConnection())).Returns(connection);

        IllegalStateException theException = new IllegalStateException(EXCEPTION_MESSAGE);

        IErrorHandler errorHandler = A.Fake<IErrorHandler>();
        errorHandler.HandleError(theException);

        IMessage message = A.Fake<IMessage>();

        container.ConnectionFactory = connectionFactory;
        container.DestinationName = DESTINATION_NAME;
        container.MessageListener = new BadSessionAwareMessageListener(theException);
        container.ErrorHandler = errorHandler;
        container.AfterPropertiesSet();

        // manually trigger an Exception with the above bad MessageListener...
        messageConsumer.SendMessage(message);
    }

    [Test]
    public void BothPropertiesNameTheSubscription()
    {
        container.DurableSubscriptionName = "first";
        Assert.That(container.SubscriptionName, Is.EqualTo("first"));

        container.SubscriptionName = "second";
        container.MessageListener = A.Fake<IMessageListener>();
        Assert.That(container.DurableSubscriptionName, Is.EqualTo("second"));
        Assert.Throws<ArgumentNullException>(() => container.DurableSubscriptionName = null);
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void SubscriptionWithoutANameHasTheOneOfTheListenerClass(bool durable, bool shared)
    {
        BadSessionAwareMessageListener listener = new BadSessionAwareMessageListener(null);
        ISession session = A.Fake<ISession>();
        ITopic topic = A.Fake<ITopic>();
        A.CallTo(() => session.GetTopic(DESTINATION_NAME)).Returns(topic);
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(connection).WithReturnType<ISession>().Returns(session);
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);

        container.ConnectionFactory = connectionFactory;
        container.DestinationName = DESTINATION_NAME;
        container.PubSubDomain = true;
        container.SubscriptionDurable = durable;
        container.SubscriptionShared = shared;
        container.MessageListener = listener;
        container.AfterPropertiesSet();

        string name = listener.GetType().FullName;
        A.CallTo(() => session.CreateDurableConsumer(topic, name, null, false)).MustHaveHappened(shared ? 0 : 1, Times.Exactly);
        A.CallTo(() => session.CreateSharedConsumer(topic, name, null)).MustHaveHappened(shared && !durable ? 1 : 0, Times.Exactly);
        A.CallTo(() => session.CreateSharedDurableConsumer(topic, name, null)).MustHaveHappened(shared && durable ? 1 : 0, Times.Exactly);
    }

    internal class BadSessionAwareMessageListener : ISessionAwareMessageListener
    {
        private NMSException exception;

        public BadSessionAwareMessageListener(NMSException exception)
        {
            this.exception = exception;
        }

        public void OnMessage(IMessage message, ISession session)
        {
            throw exception;
        }
    }

    internal class SimpleMessageConsumer : IMessageConsumer
    {
        public string MessageSelector { get; }
        public event MessageListener Listener;
        public event AsyncMessageListener AsyncListener;

        public void SendMessage(IMessage message)
        {
            Listener(message);
        }

        public void SendAsyncMessage(IMessage message)
        {
            AsyncListener(message, CancellationToken.None);
        }

        public IMessage Receive()
        {
            throw new NotImplementedException();
        }

        public Task<IMessage> ReceiveAsync()
        {
            throw new NotImplementedException();
        }

        public IMessage Receive(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        public Task<IMessage> ReceiveAsync(TimeSpan timeout)
        {
            throw new NotImplementedException();
        }

        public IMessage ReceiveNoWait()
        {
            throw new NotImplementedException();
        }

        public void Close()
        {
            throw new NotImplementedException();
        }

        public Task CloseAsync()
        {
            throw new NotImplementedException();
        }

        public ConsumerTransformerDelegate ConsumerTransformer
        {
            get { throw new NotImplementedException(); }
            set { throw new NotImplementedException(); }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }
}
