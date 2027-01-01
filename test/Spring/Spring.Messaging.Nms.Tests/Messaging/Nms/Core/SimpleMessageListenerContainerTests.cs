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
using Spring.Messaging.Nms.Connections;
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

    [Test]
    public void StopClosesTheSessionsOnASharedConnection([Values] bool caching)
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory(caching);
        Listen(connectionFactory, A.Fake<IMessageListener>());
        Assert.That(provider.Sessions, Has.Count.EqualTo(1));

        container.Stop();
        container.Stop();
        A.CallTo(() => provider.Sessions[0].Close()).MustHaveHappenedOnceExactly();
        A.CallTo(() => provider.Connection.Stop()).MustNotHaveHappened();

        container.Start();
        container.Start();
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
        A.CallTo(() => provider.Sessions[1].Close()).MustNotHaveHappened();

        container.Dispose();
        A.CallTo(() => provider.Sessions[1].Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AMessageThatArrivesWhileTheSessionClosesIsHandled()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        IMessageListener listener = A.Fake<IMessageListener>();
        Listen(connectionFactory, listener);
        IMessage message = A.Fake<IMessage>();
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() => provider.Consumers[0].SendMessage(message));

        container.Stop();

        A.CallTo(() => listener.OnMessage(message)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AHandlerThatStopsTheContainerFinishesBeforeItsSessionCloses([Values] bool onAnotherThread)
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        bool closedTooEarly = false;
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            if (onAnotherThread)
            {
                Task.Run(container.Stop).GetAwaiter().GetResult();
            }
            else
            {
                container.Stop();
            }

            closedTooEarly = closed.IsSet;
        });
        Listen(connectionFactory, listener);
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(closed.Set);

        provider.Consumers[0].SendMessage(A.Fake<IMessage>());

        Assert.That(closed.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(closedTooEarly, Is.False);
    }

    [Test]
    public void ThereIsNoConsumerBeforeTheFirstStart()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        container.AutoStartup = false;
        Listen(connectionFactory, A.Fake<IMessageListener>());
        Assert.That(provider.Sessions, Is.Empty);

        container.Start();
        Assert.That(provider.Consumers, Has.Count.EqualTo(1));
    }

    [Test]
    public void AFailedStartLeavesNoSessionBehind()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        container.AutoStartup = false;
        container.ConcurrentConsumers = 2;
        Listen(connectionFactory, A.Fake<IMessageListener>());

        provider.FailingConsumer = 2;
        Assert.That(() => container.Start(), Throws.TypeOf<NMSException>());
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
        A.CallTo(() => provider.Sessions[0].Close()).MustHaveHappenedOnceExactly();
        A.CallTo(() => provider.Sessions[1].Close()).MustHaveHappenedOnceExactly();

        container.Start();
        Assert.That(provider.Sessions, Has.Count.EqualTo(4));
    }

    // The consumer of a topic is its subscription. It goes only if it would receive in spite of the stop.
    [TestCase(false, false)]
    [TestCase(true, true)]
    public void StopKeepsTheSubscriptionToATopicIfItCan(bool shared, bool closes)
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory sharedFactory = provider.NewSharedFactory();
        container.PubSubDomain = true;
        Listen(shared ? sharedFactory : provider.ConnectionFactory, A.Fake<IMessageListener>());

        container.Stop();
        A.CallTo(() => provider.Sessions[0].Close()).MustHaveHappened(closes ? 1 : 0, Times.Exactly);
        container.Start();
        Assert.That(provider.Sessions, Has.Count.EqualTo(closes ? 2 : 1));
    }

    [Test]
    public void StartKeepsTheSessionThatTheHandlerHasNotLeftYet([Values] bool inHandler)
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            if (inHandler)
            {
                container.Start();
            }
            else
            {
                using (ExecutionContext.SuppressFlow())
                {
                    Task starting = Task.Run(container.Start);
                    Assert.That(starting.Wait(TimeSpan.FromSeconds(30)), Is.True, "Start() waits for the handler that waits for it");
                }
            }
        });
        Listen(connectionFactory, listener);

        provider.Consumers[0].SendMessage(A.Fake<IMessage>());
        container.Stop();

        Assert.That(provider.Sessions, Has.Count.EqualTo(1));
        A.CallTo(() => provider.Sessions[0].Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AHandlerThatDisposesItsContainerStopsTheConnectionOnlyAfterItsSessionIsClosed()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim released = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        bool connectionRan = false;
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Dispose();
            connectionRan = provider.Connection.IsStarted;
        });
        Listen(provider.ConnectionFactory, listener);
        A.CallTo(() => provider.Connection.Close()).Invokes(released.Set);

        provider.Consumers[0].SendMessage(A.Fake<IMessage>());

        // ActiveMQ closes a session of a stopped connection without waiting for the message to be acknowledged.
        Assert.That(released.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(connectionRan, Is.True);
        A.CallTo(() => provider.Sessions[0].Close()).MustHaveHappened()
            .Then(A.CallTo(() => provider.Connection.Stop()).MustHaveHappened())
            .Then(A.CallTo(() => provider.Connection.Close()).MustHaveHappened());
    }

    [Test]
    public void StartWaitsForASessionThatIsClosing()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Listen(connectionFactory, A.Fake<IMessageListener>());
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closing.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });

        Task stopping = Task.Run(container.Stop);
        Assert.That(closing.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Task starting = Task.Run(container.Start);
        Assert.That(starting.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "a second consumer beside the first one");
        release.Set();

        Assert.That(Task.WaitAll(new[] { stopping, starting }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
    }

    [Test]
    public void AnExceptionOfTheConnectionClosesTheSessions()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Listen(connectionFactory, A.Fake<IMessageListener>());
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closed.Set();
            release.Wait(TimeSpan.FromSeconds(30));
            throw new NMSException("The connection is dead");
        });

        // Neither a close that takes long nor one that fails gets in the way of the recovery.
        Task reported = Task.Run(() => container.OnException(new NMSException("Lost")));
        Assert.That(reported.Wait(TimeSpan.FromSeconds(10)), Is.True);

        Assert.That(closed.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => provider.Sessions.Count == 2, TimeSpan.FromSeconds(10)), Is.True);
        release.Set();
    }

    [Test]
    public void TheRecoveryHasAThreadOfItsOwn()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim returned = new ManualResetEventSlim();
        using ManualResetEventSlim recovered = new ManualResetEventSlim();
        IExceptionListener exceptionListener = A.Fake<IExceptionListener>();
        // ActiveMQ can report an exception on a thread that the recovery has to wait for.
        A.CallTo(() => exceptionListener.OnException(A<Exception>._)).Invokes(() =>
        {
            if (returned.Wait(TimeSpan.FromSeconds(10)))
            {
                recovered.Set();
            }
        });
        container.ExceptionListener = exceptionListener;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());

        container.OnException(new NMSException("Lost"));
        returned.Set();

        Assert.That(recovered.Wait(TimeSpan.FromSeconds(30)), Is.True, "OnException waits for the recovery");
        Assert.That(SpinWait.SpinUntil(() => provider.Sessions.Count == 2, TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void StartConnectsAnewAfterAStopDuringTheRecovery([Values] bool givenUp)
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim tried = new ManualResetEventSlim();
        bool brokerIsDown = false;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (!brokerIsDown)
            {
                return provider.Connection;
            }

            tried.Set();
            throw new NMSException("The broker is down");
        });
        container.RecoveryInterval = TimeSpan.FromMilliseconds(10);
        if (givenUp)
        {
            container.MaxRecoveryTime = TimeSpan.Zero;
        }

        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());

        brokerIsDown = true;
        Task.Run(() => container.OnException(new NMSException("Lost")));
        Assert.That(tried.Wait(TimeSpan.FromSeconds(30)), Is.True);
        if (givenUp)
        {
            Thread.Sleep(500);
        }

        container.Stop();
        brokerIsDown = false;
        Fake.ClearRecordedCalls(provider.ConnectionFactory);
        container.Start();

        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedOnceExactly();
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
    }

    /// <summary>
    /// The attempt must not hide from Start() that the connection it finds is the failed one.
    /// </summary>
    [Test]
    public void StartConnectsAnewWhenAnAttemptOfTheRecoveryIsAboutToFail()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim trying = new ManualResetEventSlim();
        using ManualResetEventSlim fail = new ManualResetEventSlim();
        bool brokerIsDown = false;
        int connected = 0;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (!Volatile.Read(ref brokerIsDown))
            {
                Interlocked.Increment(ref connected);
                return provider.Connection;
            }

            trying.Set();
            fail.Wait(TimeSpan.FromSeconds(30));
            throw new NMSException("The broker is down");
        });
        // the recovery doesn't get to its next attempt
        container.RecoveryInterval = TimeSpan.FromSeconds(60);
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());

        Volatile.Write(ref brokerIsDown, true);
        container.OnException(new NMSException("Lost"));
        Assert.That(trying.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Task stopping = Task.Run(container.Stop);
        Assert.That(SpinWait.SpinUntil(() => !container.IsRunning, TimeSpan.FromSeconds(30)), Is.True);
        Task starting = Task.Run(container.Start);
        // time for Start() to get as far as the attempt lets it
        Thread.Sleep(200);
        Volatile.Write(ref brokerIsDown, false);
        fail.Set();

        Assert.That(Task.WaitAll([stopping, starting], TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(connected, Is.EqualTo(2));
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
    }

    [Test]
    public void StartConnectsAnewAfterTheConnectionHasFailedDuringAStop()
    {
        FakeProvider provider = new FakeProvider();
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        container.Stop();

        container.OnException(new NMSException("Lost"));
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedOnceExactly();

        container.Start();
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => provider.Connection.Close()).MustHaveHappenedOnceExactly();
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
    }

    // Closing a connection closes its sessions too, without waiting for one that is being closed already.
    [Test]
    public void TheRecoveryClosesAConnectionOfItsOwnAfterItsSessions()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closing.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });

        container.OnException(new NMSException("Lost"));
        Assert.That(closing.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Thread.Sleep(500);
        // Nor do sessions belong on a connection that is about to be replaced.
        container.Start();

        A.CallTo(() => provider.Connection.Close()).MustNotHaveHappened();
        Assert.That(provider.Sessions, Has.Count.EqualTo(1));

        release.Set();
        Assert.That(SpinWait.SpinUntil(() => provider.Sessions.Count == 2, TimeSpan.FromSeconds(10)), Is.True);
        A.CallTo(() => provider.Connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void StartWaitsForTheHandlerBeforeItClosesTheConnectionThatFailed()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            stopped.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });
        Listen(provider.ConnectionFactory, listener);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(stopped.Wait(TimeSpan.FromSeconds(30)), Is.True);

        container.OnException(new NMSException("Lost"));
        Task starting = Task.Run(container.Start);
        Assert.That(starting.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the handler");
        A.CallTo(() => provider.Connection.Close()).MustNotHaveHappened();

        release.Set();
        Assert.That(Task.WaitAll(new[] { handling, starting }, TimeSpan.FromSeconds(30)), Is.True);
        A.CallTo(() => provider.Connection.Close()).MustHaveHappenedOnceExactly();
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
    }

    // Whatever stops or closes a connection can be waiting for the handler, and holds the connection meanwhile.
    [Test]
    public void AHandlersCallsDoNotWaitForTheConnection([Values] bool topic)
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using ManualResetEventSlim returned = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer { PubSubDomain = topic };
        container = locked;
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(30));
            container.Stop();
            if (!topic)
            {
                container.Start();
            }

            returned.Set();
        });
        Listen(provider.ConnectionFactory, listener);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(entered.Wait(TimeSpan.FromSeconds(30)), Is.True);

        Monitor.Enter(locked.ConnectionMonitor);
        try
        {
            release.Set();
            Assert.That(returned.Wait(TimeSpan.FromSeconds(10)), Is.True, "the handler waits for the connection");
        }
        finally
        {
            Monitor.Exit(locked.ConnectionMonitor);
        }

        Assert.That(handling.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => provider.Connection.IsStarted != topic, TimeSpan.FromSeconds(10)), Is.True);
        if (!topic)
        {
            Assert.That(SpinWait.SpinUntil(() => provider.Starts == 2, TimeSpan.FromSeconds(10)), Is.True, "no start");
        }

        Assert.That(provider.Sessions, Has.Count.EqualTo(1));
    }

    [Test]
    public void AnotherStartCreatesNoConsumerOnAConnectionThatIsBeingReplaced()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim restart = new ManualResetEventSlim();
        using ManualResetEventSlim restarted = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            stopped.Set();
            restart.Wait(TimeSpan.FromSeconds(30));
            container.Start();
            restarted.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });
        Listen(provider.ConnectionFactory, listener);
        int sessionsAtClose = 0;
        A.CallTo(() => provider.Connection.Close()).Invokes(() => sessionsAtClose = provider.Sessions.Count);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(stopped.Wait(TimeSpan.FromSeconds(30)), Is.True);

        // The recovery finds the container stopped. The handler's Start() then waits for the handler, to close the
        // connection that failed.
        container.OnException(new NMSException("Lost"));
        Thread.Sleep(500);
        restart.Set();
        Assert.That(restarted.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Thread.Sleep(500);
        Assert.That(Task.Run(container.Start).Wait(TimeSpan.FromSeconds(30)), Is.True);
        release.Set();

        Assert.That(handling.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => sessionsAtClose > 0 && provider.Sessions.Count == 2, TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(sessionsAtClose, Is.EqualTo(1), "a session was created on the connection that failed");
    }

    [Test]
    public void AHandlersStartThatCannotConnectIsTriedAgain([Values] bool topic)
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim restart = new ManualResetEventSlim();
        bool brokerIsDown = false;
        int attempts = 0;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (!brokerIsDown)
            {
                return provider.Connection;
            }

            Interlocked.Increment(ref attempts);
            throw new NMSException("The broker is down");
        });
        container.PubSubDomain = topic;
        container.RecoveryInterval = TimeSpan.FromMilliseconds(10);
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            stopped.Set();
            restart.Wait(TimeSpan.FromSeconds(30));
            container.Start();
        });
        Listen(provider.ConnectionFactory, listener);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(stopped.Wait(TimeSpan.FromSeconds(30)), Is.True);
        // The connection of a topic is stopped by the handler's Stop(), so the new one has to be started again.
        Assert.That(SpinWait.SpinUntil(() => provider.Connection.IsStarted != topic, TimeSpan.FromSeconds(10)), Is.True);

        container.OnException(new NMSException("Lost"));
        Thread.Sleep(500);
        brokerIsDown = true;
        restart.Set();
        Assert.That(handling.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref attempts) > 1, TimeSpan.FromSeconds(10)), Is.True, "tried once");
        brokerIsDown = false;

        Assert.That(SpinWait.SpinUntil(() => provider.Sessions.Count == 2 && provider.Connection.IsStarted, TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void StartCreatesNothingAfterADisposeThatCameWhileItWaited()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            stopped.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });
        Listen(provider.ConnectionFactory, listener);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(stopped.Wait(TimeSpan.FromSeconds(30)), Is.True);

        container.OnException(new NMSException("Lost"));
        Task starting = Task.Run(container.Start);
        Thread.Sleep(500);
        Task disposing = Task.Run(container.Dispose);
        Thread.Sleep(500);
        release.Set();

        Assert.That(Task.WaitAll(new[] { handling, starting, disposing }, TimeSpan.FromSeconds(30)), Is.True);
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedOnceExactly();
        Assert.That(provider.Sessions, Has.Count.EqualTo(1));
        Assert.That(container.IsRunning, Is.False);
    }

    [Test]
    public void AStartThatFailsLeavesTheRecoveryToConnect()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim restart = new ManualResetEventSlim();
        using ManualResetEventSlim held = new ManualResetEventSlim();
        using ManualResetEventSlim proceed = new ManualResetEventSlim();
        using ManualResetEventSlim sleeping = new ManualResetEventSlim();
        using ManualResetEventSlim wake = new ManualResetEventSlim();
        bool brokerIsDown = false;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(
            () => brokerIsDown ? throw new NMSException("The broker is down") : provider.Connection);
        LockedListenerContainer locked = new LockedListenerContainer
        {
            Sleep = () =>
            {
                sleeping.Set();
                wake.Wait(TimeSpan.FromSeconds(30));
            }
        };
        container = locked;
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            stopped.Set();
            restart.Wait(TimeSpan.FromSeconds(30));
            container.Start();
        });
        Listen(provider.ConnectionFactory, listener);
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(stopped.Wait(TimeSpan.FromSeconds(30)), Is.True);
        container.OnException(new NMSException("Lost"));
        Thread.Sleep(500);

        // A Start() from outside finds the container stopped, and is held where it waits for the handler.
        Thread outside = null;
        locked.BeforeConnectionFactoryRead = () =>
        {
            if (Thread.CurrentThread == outside)
            {
                outside = null;
                held.Set();
                proceed.Wait(TimeSpan.FromSeconds(30));
            }
        };
        Task starting = Task.Run(() =>
        {
            outside = Thread.CurrentThread;
            container.Start();
        });
        Assert.That(held.Wait(TimeSpan.FromSeconds(30)), Is.True);

        // Meanwhile the handler's Start() can't connect, and the recovery waits to try again.
        brokerIsDown = true;
        restart.Set();
        Assert.That(handling.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(sleeping.Wait(TimeSpan.FromSeconds(30)), Is.True);

        proceed.Set();
        Assert.That(() => starting.Wait(TimeSpan.FromSeconds(30)), Throws.TypeOf<AggregateException>());
        brokerIsDown = false;
        wake.Set();

        Assert.That(SpinWait.SpinUntil(() => provider.Sessions.Count == 2 && provider.Connection.IsStarted, TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void StartCreatesNothingAfterADisposeThatCameWhileItConnected()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim connecting = new ManualResetEventSlim();
        using ManualResetEventSlim proceed = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer { AutoStartup = false };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        locked.BeforeConnect = () =>
        {
            connecting.Set();
            proceed.Wait(TimeSpan.FromSeconds(30));
        };

        Task starting = Task.Run(container.Start);
        Assert.That(connecting.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Task disposing = Task.Run(container.Dispose);
        Assert.That(SpinWait.SpinUntil(() => !container.Active, TimeSpan.FromSeconds(10)), Is.True);
        proceed.Set();

        Assert.That(Task.WaitAll(new[] { starting, disposing }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(provider.Sessions, Is.Empty);
        Assert.That(container.IsRunning, Is.False);
        Assert.That(container.Active, Is.False);
    }

    // A shared connection isn't closed by Shutdown(), so the container can go on with it.
    [Test]
    public void StartAfterShutdownReceivesAgainOnASharedConnection()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            container.Start();
        });
        Listen(connectionFactory, listener);
        container.Shutdown();

        container.Start();
        Assert.That(provider.Consumers, Has.Count.EqualTo(2));
        provider.Consumers[1].SendMessage(A.Fake<IMessage>());

        // The handler's own calls work again as well.
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).MustHaveHappenedOnceExactly();
        Assert.That(container.IsRunning, Is.True);
        A.CallTo(() => provider.Sessions[1].Close()).MustNotHaveHappened();
    }

    [Test]
    public void TheErrorHandlerIsCalledAfterAShutdownAndAStart()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        IErrorHandler errorHandler = A.Fake<IErrorHandler>();
        IMessageListener listener = A.Fake<IMessageListener>();
        InvalidOperationException failure = new InvalidOperationException("Cannot handle the message");
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Throws(failure);
        container.ErrorHandler = errorHandler;
        Listen(connectionFactory, listener);
        container.Shutdown();
        Assert.That(container.Active, Is.False);

        container.Start();
        provider.Consumers[1].SendMessage(A.Fake<IMessage>());

        Assert.That(container.Active, Is.True);
        A.CallTo(() => errorHandler.HandleError(failure)).MustHaveHappenedOnceExactly();
    }

    // A listener's Start() takes no shutdown back.
    [Test]
    public void AHandlersStartAfterItsShutdownLeavesTheContainerInactive()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Shutdown();
            container.Start();
        });
        Listen(connectionFactory, listener);

        provider.Consumers[0].SendMessage(A.Fake<IMessage>());

        Assert.That(container.Active, Is.False);
        Assert.That(container.IsRunning, Is.False);
    }

    [Test]
    public void StartAfterShutdownThrowsWithAConnectionOfItsOwn()
    {
        FakeProvider provider = new FakeProvider();
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        container.Shutdown();
        A.CallTo(() => provider.Connection.Close()).MustHaveHappenedOnceExactly();
        // A closed connection creates no session.
        A.CallTo(provider.Connection).WithReturnType<ISession>().Throws(new NMSException("Closed"));

        Assert.That(() => container.Start(), Throws.TypeOf<NMSException>());
    }

    [Test]
    public void StartDoesNothingWhileAShutdownWaitsForTheHandler()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        Listen(connectionFactory, A.Fake<IMessageListener>());
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closing.Set();
            closed.Wait(TimeSpan.FromSeconds(30));
        });
        Task disposing = Task.Run(container.Shutdown);
        Assert.That(closing.Wait(TimeSpan.FromSeconds(30)), Is.True);

        Assert.That(Task.Run(container.Start).Wait(TimeSpan.FromSeconds(10)), Is.True, "waits for the shutdown");
        closed.Set();

        Assert.That(disposing.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(container.IsRunning, Is.False);
        Assert.That(container.Active, Is.False);
        Assert.That(provider.Sessions, Has.Count.EqualTo(1));
    }

    // The handler's Shutdown() leaves the release of the connection to whoever closes the last session.
    [Test]
    public void StartAfterAHandlersShutdownKeepsTheConnection()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() => container.Shutdown());
        Listen(provider.ConnectionFactory, listener);
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closing.Set();
            closed.Wait(TimeSpan.FromSeconds(30));
        });
        provider.Consumers[0].SendMessage(A.Fake<IMessage>());
        Assert.That(closing.Wait(TimeSpan.FromSeconds(30)), Is.True);

        Task starting = Task.Run(container.Start);
        Assert.That(starting.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the session");
        closed.Set();

        Assert.That(starting.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(provider.Sessions, Has.Count.EqualTo(2));
        Assert.That(container.IsRunning, Is.True);
        Thread.Sleep(500);
        A.CallTo(() => provider.Connection.Close()).MustNotHaveHappened();
    }

    // Once a connection is stopped, closing a session doesn't wait for the handler at work on it.
    [Test]
    public void AHandlersStartClosesTheSessionsBeforeItStopsTheConnectionAgain()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim connected = new ManualResetEventSlim();
        using ManualResetEventSlim proceed = new ManualResetEventSlim();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim closed = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer();
        container = locked;
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            container.Stop();
            container.Start();
            release.Wait(TimeSpan.FromSeconds(30));
        });
        Listen(provider.ConnectionFactory, listener);
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() =>
        {
            closing.Set();
            closed.Wait(TimeSpan.FromSeconds(30));
        });
        locked.AfterConnectionStart = () =>
        {
            connected.Set();
            proceed.Wait(TimeSpan.FromSeconds(30));
        };
        Task handling = Task.Run(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        Assert.That(connected.Wait(TimeSpan.FromSeconds(30)), Is.True);

        // The Stop() comes while the handler's Start() is at the connection.
        Task stopping = Task.Run(container.Stop);
        Assert.That(closing.Wait(TimeSpan.FromSeconds(30)), Is.True);
        proceed.Set();
        Thread.Sleep(500);
        A.CallTo(() => provider.Connection.Stop()).MustNotHaveHappened();

        closed.Set();
        release.Set();
        Assert.That(Task.WaitAll(new[] { handling, stopping }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => !provider.Connection.IsStarted, TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void NoConnectionIsCreatedForAContainerDisposedDuringTheRecovery()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim reached = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer
        {
            BeforeRefresh = () =>
            {
                reached.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }
        };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        container.OnException(new NMSException("Lost"));
        Assert.That(reached.Wait(TimeSpan.FromSeconds(30)), Is.True);

        // The recovery finds the container running, and then has to wait for the connection.
        Monitor.Enter(locked.ConnectionMonitor);
        try
        {
            release.Set();
            Thread.Sleep(500);
            container.Dispose();
        }
        finally
        {
            Monitor.Exit(locked.ConnectionMonitor);
        }

        Thread.Sleep(500);
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedOnceExactly();
    }

    // AMQP refuses to stop a connection from a delivery, and knows one by a mark that such work carries on too.
    [Test]
    public void WorkThatAHandlerLeftBehindCanStopAContainerWithATopicSubscription()
    {
        AsyncLocal<bool> delivering = new AsyncLocal<bool>();
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim returned = new ManualResetEventSlim();
        Task leftBehind = null;
        IMessageListener handler = A.Fake<IMessageListener>();
        A.CallTo(() => handler.OnMessage(A<IMessage>._)).Invokes(() => leftBehind = Task.Run(() =>
        {
            returned.Wait(TimeSpan.FromSeconds(10));
            container.Stop();
        }));
        container.PubSubDomain = true;
        Listen(provider.ConnectionFactory, handler);
        bool started = true;
        A.CallTo(() => provider.Connection.IsStarted).ReturnsLazily(() => Volatile.Read(ref started));
        A.CallTo(() => provider.Connection.Stop()).Invokes(() =>
        {
            if (delivering.Value)
            {
                throw new IllegalStateException("Cannot stop the connection from a delivery");
            }

            Volatile.Write(ref started, false);
        });
        delivering.Value = true;
        provider.Consumers[0].SendMessage(A.Fake<IMessage>());
        delivering.Value = false;

        returned.Set();

        Assert.That(() => leftBehind.Wait(TimeSpan.FromSeconds(10)), Throws.Nothing);
        Assert.That(SpinWait.SpinUntil(() => !Volatile.Read(ref started), TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void StopReturnsWhileTheConnectionStarts()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim starting = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        container.AutoStartup = false;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        provider.BeforeStart = () =>
        {
            starting.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        Task start = OnItsOwnThread(container.Start);
        Task stop = null;
        try
        {
            Assert.That(starting.Wait(TimeSpan.FromSeconds(30)), Is.True);
            stop = OnItsOwnThread(container.Stop);
            Assert.That(stop.Wait(TimeSpan.FromSeconds(10)), Is.True, "waits for the connection");
        }
        finally
        {
            release.Set();
        }

        Assert.That(Task.WaitAll(new[] { start, stop }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(SpinWait.SpinUntil(() => !provider.Connection.IsStarted, TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(provider.Consumers, Is.Empty);
    }

    [Test]
    public void DisposeReturnsWhileASharedConnectionStarts()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim starting = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        container.AutoStartup = false;
        Listen(connectionFactory, A.Fake<IMessageListener>());
        provider.BeforeStart = () =>
        {
            starting.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        Task start = OnItsOwnThread(container.Start);
        Task dispose = null;
        try
        {
            Assert.That(starting.Wait(TimeSpan.FromSeconds(30)), Is.True);
            dispose = OnItsOwnThread(container.Dispose);
            Assert.That(dispose.Wait(TimeSpan.FromSeconds(10)), Is.True, "waits for the connection");
        }
        finally
        {
            release.Set();
        }

        Assert.That(Task.WaitAll(new[] { start, dispose }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(container.IsRunning, Is.False);
        Assert.That(provider.Consumers, Is.Empty);
    }

    // A connection that is being closed still holds its client id.
    [Test]
    public void DisposeWaitsForAConnectionOfItsOwnThatStarts()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim starting = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        container.AutoStartup = false;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        provider.BeforeStart = () =>
        {
            starting.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        Task start = OnItsOwnThread(container.Start);
        Task dispose = null;
        try
        {
            Assert.That(starting.Wait(TimeSpan.FromSeconds(30)), Is.True);
            dispose = OnItsOwnThread(container.Dispose);
            Assert.That(dispose.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the connection");
        }
        finally
        {
            release.Set();
        }

        Assert.That(Task.WaitAll(new[] { start, dispose }, TimeSpan.FromSeconds(30)), Is.True);
        A.CallTo(() => provider.Connection.Close()).MustHaveHappenedOnceExactly();
        Assert.That(provider.Consumers, Is.Empty);
    }

    [Test]
    public void StopWhileAConsumerIsCreatedReturnsAndNoHandlerRuns()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim creating = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer { AutoStartup = false };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        locked.AfterCreateConsumer = () =>
        {
            creating.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        Task start = OnItsOwnThread(container.Start);
        Task stop = null;
        try
        {
            Assert.That(creating.Wait(TimeSpan.FromSeconds(30)), Is.True);
            stop = OnItsOwnThread(container.Stop);
            Assert.That(stop.Wait(TimeSpan.FromSeconds(10)), Is.True, "waits for the consumer");
        }
        finally
        {
            release.Set();
        }

        Assert.That(Task.WaitAll(new[] { start, stop }, TimeSpan.FromSeconds(30)), Is.True);
        Assert.That(
            SpinWait.SpinUntil(() => Fake.GetCalls(provider.Sessions[0]).Any(call => call.Method.Name == nameof(ISession.Close)), TimeSpan.FromSeconds(10)),
            Is.True);
        Assert.That(provider.Consumers[0].HasListener, Is.False);
    }

    // Until the broker has the subscription, another consumer of it would be refused.
    [Test]
    public void StopOfADurableSubscriptionWaitsForTheConsumerBeingCreated()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim creating = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer
        {
            AutoStartup = false,
            PubSubDomain = true,
            SubscriptionDurable = true,
            DurableSubscriptionName = "subscription"
        };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        locked.AfterCreateConsumer = () =>
        {
            creating.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        };
        Task start = OnItsOwnThread(container.Start);
        Task stop = null;
        try
        {
            Assert.That(creating.Wait(TimeSpan.FromSeconds(30)), Is.True);
            stop = OnItsOwnThread(container.Stop);
            Assert.That(stop.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the consumer");
        }
        finally
        {
            release.Set();
        }

        Assert.That(Task.WaitAll(new[] { start, stop }, TimeSpan.FromSeconds(30)), Is.True);
    }

    [Test]
    public void StopWhileTheRecoveryConnectsWaitsForTheHandlerButNotForTheConnection()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim atWork = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using ManualResetEventSlim connecting = new ManualResetEventSlim();
        using ManualResetEventSlim connect = new ManualResetEventSlim();
        int connections = 0;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (Interlocked.Increment(ref connections) > 1)
            {
                connecting.Set();
                connect.Wait(TimeSpan.FromSeconds(30));
            }

            return provider.Connection;
        });
        IMessageListener listener = A.Fake<IMessageListener>();
        A.CallTo(() => listener.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            atWork.Set();
            release.Wait(TimeSpan.FromSeconds(30));
        });
        Listen(connectionFactory, listener);
        // As ActiveMQ does, closing the session waits for its handler.
        A.CallTo(() => provider.Sessions[0].Close()).Invokes(() => release.Wait(TimeSpan.FromSeconds(30)));
        Task handling = OnItsOwnThread(() => provider.Consumers[0].SendMessage(A.Fake<IMessage>()));
        try
        {
            Assert.That(atWork.Wait(TimeSpan.FromSeconds(30)), Is.True);
            connectionFactory.ResetConnection();
            container.OnException(new NMSException("Lost"));
            Assert.That(connecting.Wait(TimeSpan.FromSeconds(30)), Is.True);

            Task stop = OnItsOwnThread(container.Stop);
            Assert.That(stop.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the handler");
            release.Set();
            Assert.That(stop.Wait(TimeSpan.FromSeconds(10)), Is.True, "waits for the connection");
        }
        finally
        {
            release.Set();
            connect.Set();
        }

        Assert.That(handling.Wait(TimeSpan.FromSeconds(30)), Is.True);
        Thread.Sleep(500);
        Assert.That(provider.Consumers, Has.Count.EqualTo(1));
        Assert.That(provider.Connection.IsStarted, Is.False);
    }

    [Test]
    public void StopFromTheWaitBetweenTwoRecoveryAttemptsReturns()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        bool brokerIsDown = false;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(
            () => Volatile.Read(ref brokerIsDown) ? throw new NMSException("The broker is down") : provider.Connection);
        LockedListenerContainer locked = new LockedListenerContainer
        {
            Sleep = () =>
            {
                container.Stop();
                stopped.Set();
            }
        };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        Volatile.Write(ref brokerIsDown, true);

        container.OnException(new NMSException("Lost"));

        Assert.That(stopped.Wait(TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(container.IsRunning, Is.False);
    }

    [Test]
    public void TheExceptionListenerCanStopAndStartTheContainer()
    {
        FakeProvider provider = new FakeProvider();
        using ManualResetEventSlim restarted = new ManualResetEventSlim();
        IExceptionListener exceptionListener = A.Fake<IExceptionListener>();
        A.CallTo(() => exceptionListener.OnException(A<Exception>._)).Invokes(() =>
        {
            container.Stop();
            container.Start();
            restarted.Set();
        });
        container.ExceptionListener = exceptionListener;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());

        container.OnException(new NMSException("Lost"));

        Assert.That(restarted.Wait(TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(provider.Consumers, Has.Count.EqualTo(2));
        Assert.That(container.IsRunning, Is.True);
    }

    [Test]
    public void StartConnectsAnewAfterTheRecoveryHasGivenUp()
    {
        FakeProvider provider = new FakeProvider();
        FakeProvider replacement = new FakeProvider();
        bool brokerIsDown = false;
        int attempts = 0;
        IConnection connection = provider.Connection;
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (Volatile.Read(ref brokerIsDown))
            {
                Interlocked.Increment(ref attempts);
                throw new NMSException("The broker is down");
            }

            return Volatile.Read(ref connection);
        });
        container.RecoveryInterval = TimeSpan.FromMilliseconds(10);
        container.MaxRecoveryTime = TimeSpan.FromMilliseconds(50);
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        Volatile.Write(ref brokerIsDown, true);
        container.OnException(new NMSException("Lost"));
        Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref attempts) > 0, TimeSpan.FromSeconds(10)), Is.True);

        // It gives up, and leaves the broker alone from then on.
        Thread.Sleep(1000);
        int tried = Volatile.Read(ref attempts);
        Thread.Sleep(300);
        Assert.That(Volatile.Read(ref attempts), Is.EqualTo(tried));

        Volatile.Write(ref connection, replacement.Connection);
        Volatile.Write(ref brokerIsDown, false);
        container.Start();

        Assert.That(replacement.Sessions, Has.Count.EqualTo(1));
        Assert.That(replacement.Connection.IsStarted, Is.True);
    }

    [Test]
    public void TheRecoveryDoesNotBringADisposedConnectionFactoryBack()
    {
        FakeProvider provider = new FakeProvider();
        using SingleConnectionFactory connectionFactory = provider.NewSharedFactory();
        using ManualResetEventSlim reached = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        LockedListenerContainer locked = new LockedListenerContainer
        {
            BeforeRefresh = () =>
            {
                reached.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }
        };
        container = locked;
        Listen(connectionFactory, A.Fake<IMessageListener>());
        container.OnException(new NMSException("Lost"));
        Assert.That(reached.Wait(TimeSpan.FromSeconds(30)), Is.True);

        connectionFactory.Dispose();
        release.Set();

        Thread.Sleep(500);
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).MustHaveHappenedOnceExactly();
    }

    // The provider takes over the context of the thread that connects, for the threads it delivers on: the culture, say.
    [Test]
    public void TheThreadThatCallsStartConnectsAndCreatesTheConsumers()
    {
        FakeProvider provider = new FakeProvider();
        List<Thread> threads = new List<Thread>();
        A.CallTo(() => provider.ConnectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            threads.Add(Thread.CurrentThread);
            return provider.Connection;
        });
        provider.BeforeStart = () => threads.Add(Thread.CurrentThread);
        LockedListenerContainer locked = new LockedListenerContainer { AfterCreateConsumer = () => threads.Add(Thread.CurrentThread) };
        container = locked;
        Listen(provider.ConnectionFactory, A.Fake<IMessageListener>());
        container.Stop();

        container.Start();

        Assert.That(threads, Has.Count.EqualTo(5));
        Assert.That(threads, Is.All.SameAs(Thread.CurrentThread));
    }

    private static Task OnItsOwnThread(Action action) =>
        Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private void Listen(IConnectionFactory connectionFactory, IMessageListener listener)
    {
        container.ConnectionFactory = connectionFactory;
        container.DestinationName = DESTINATION_NAME;
        container.MessageListener = listener;
        container.AfterPropertiesSet();
    }

    /// <summary>
    /// A connection that knows if it is started, and records its sessions and consumers.
    /// </summary>
    private sealed class FakeProvider
    {
        private bool started;

        public FakeProvider()
        {
            A.CallTo(() => Connection.Start()).Invokes(() =>
            {
                BeforeStart?.Invoke();
                started = true;
                Starts++;
            });
            A.CallTo(() => Connection.Stop()).Invokes(() => started = false);
            A.CallTo(() => Connection.IsStarted).ReturnsLazily(() => started);
            A.CallTo(Connection).WithReturnType<ISession>().ReturnsLazily(NewSession);
            A.CallTo(Connection).WithReturnType<Task<ISession>>().ReturnsLazily(() => Task.FromResult(NewSession()));
            A.CallTo(() => ConnectionFactory.CreateConnection()).Returns(Connection);
        }

        public IConnectionFactory ConnectionFactory { get; } = A.Fake<IConnectionFactory>();

        public IConnection Connection { get; } = A.Fake<IConnection>();

        public List<ISession> Sessions { get; } = new List<ISession>();

        public List<SimpleMessageConsumer> Consumers { get; } = new List<SimpleMessageConsumer>();

        /// <summary>Runs in Connection.Start(), before the connection is started.</summary>
        public Action BeforeStart { get; set; }

        /// <summary>How often the connection has been started.</summary>
        public int Starts { get; private set; }

        /// <summary>Which consumer can't be created; 0 for none.</summary>
        public int FailingConsumer { get; set; }

        public SingleConnectionFactory NewSharedFactory(bool caching = false) =>
            caching ? new CachingConnectionFactory(ConnectionFactory) : new SingleConnectionFactory(ConnectionFactory);

        private ISession NewSession()
        {
            ISession session = A.Fake<ISession>();
            A.CallTo(session).WithReturnType<IMessageConsumer>().ReturnsLazily(NewConsumer);
            A.CallTo(session).WithReturnType<Task<IMessageConsumer>>().ReturnsLazily(() => Task.FromResult(NewConsumer()));
            Sessions.Add(session);
            return session;
        }

        private IMessageConsumer NewConsumer()
        {
            if (FailingConsumer > 0 && --FailingConsumer == 0)
            {
                throw new NMSException("No consumer");
            }

            Consumers.Add(new SimpleMessageConsumer());
            return Consumers[Consumers.Count - 1];
        }
    }

    private sealed class LockedListenerContainer : SimpleMessageListenerContainer
    {
        public object ConnectionMonitor => sharedConnectionMonitor;

        public Action BeforeRefresh { get; set; }

        public Action AfterConnectionStart { get; set; }

        public Action BeforeConnect { get; set; }

        public Action BeforeConnectionFactoryRead { get; set; }

        /// <summary>Runs when a consumer has been created, before its listener is registered.</summary>
        public Action AfterCreateConsumer { get; set; }

        /// <summary>Replaces the wait between two attempts of a recovery.</summary>
        public Action Sleep { get; set; }

        public override IConnectionFactory ConnectionFactory
        {
            get
            {
                BeforeConnectionFactoryRead?.Invoke();
                return base.ConnectionFactory;
            }
        }

        protected override IMessageConsumer CreateConsumer(ISession session, IDestination destination)
        {
            IMessageConsumer consumer = base.CreateConsumer(session, destination);
            AfterCreateConsumer?.Invoke();
            return consumer;
        }

        protected override void EstablishSharedConnection()
        {
            BeforeConnect?.Invoke();
            base.EstablishSharedConnection();
        }

        protected override void SleepInBetweenRecoveryAttempts()
        {
            if (Sleep != null)
            {
                Sleep();
            }
            else
            {
                base.SleepInBetweenRecoveryAttempts();
            }
        }

        protected override void StartSharedConnection()
        {
            base.StartSharedConnection();
            AfterConnectionStart?.Invoke();
        }

        protected override void RefreshConnectionUntilSuccessful()
        {
            BeforeRefresh?.Invoke();
            base.RefreshConnectionUntilSuccessful();
        }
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

        public bool HasListener => Listener != null;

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
