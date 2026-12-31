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

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// This class contains tests for CachingConnectionFactory
/// </summary>
/// <author>Mark Pollack</author>
[TestFixture]
public class CachingConnectionFactoryTests
{
    [Test]
    public void CachedSession()
    {
        IConnectionFactory connectionFactory = CreateConnectionFactory();

        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory();
        cachingConnectionFactory.TargetConnectionFactory = connectionFactory;

        IConnection con1 = cachingConnectionFactory.CreateConnection();

        ISession session1 = con1.CreateSession(AcknowledgementMode.Transactional);
        TestSession testSession = GetTestSession(session1);
        Assert.That(testSession.CreatedCount, Is.EqualTo(1));
        Assert.That(testSession.CloseCount, Is.EqualTo(0));

        session1.Close(); // won't close, will put in session cache.
        Assert.That(testSession.CloseCount, Is.EqualTo(0));

        ISession session2 = con1.CreateSession(AcknowledgementMode.Transactional);

        TestSession testSession2 = GetTestSession(session2);

        Assert.That(testSession2, Is.SameAs(testSession));

        Assert.That(testSession.CreatedCount, Is.EqualTo(1));
        Assert.That(testSession.CloseCount, Is.EqualTo(0));

        //don't explicitly call close on
    }

    private static TestSession GetTestSession(ISession session1)
    {
        CachedSession cachedSession = session1 as CachedSession;
        Assert.That(cachedSession, Is.Not.Null);
        TestSession testSession = cachedSession.TargetSession as TestSession;
        Assert.That(testSession, Is.Not.Null);
        return testSession;
    }

    [Test]
    public void CachedSessionTwoRequests()
    {
        IConnectionFactory connectionFactory = CreateConnectionFactory();

        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory();
        cachingConnectionFactory.TargetConnectionFactory = connectionFactory;
        IConnection con1 = cachingConnectionFactory.CreateConnection();

        ISession session1 = con1.CreateSession(AcknowledgementMode.Transactional);
        TestSession testSession1 = GetTestSession(session1);
        Assert.That(testSession1.CreatedCount, Is.EqualTo(1));
        Assert.That(testSession1.CloseCount, Is.EqualTo(0));

        //will create a new one, not in the cache.
        ISession session2 = con1.CreateSession(AcknowledgementMode.Transactional);
        TestSession testSession2 = GetTestSession(session2);
        Assert.That(testSession2.CreatedCount, Is.EqualTo(1));
        Assert.That(testSession2.CloseCount, Is.EqualTo(0));

        Assert.That(testSession2, Is.Not.SameAs(testSession1));

        Assert.That(session2, Is.Not.SameAs(session1));

        session1.Close(); // will be put in the cache

        ISession session3 = con1.CreateSession(AcknowledgementMode.Transactional);
        TestSession testSession3 = GetTestSession(session3);
        Assert.That(testSession3, Is.SameAs(testSession1));
        // An object of its own, which closing the first one again doesn't reach.
        Assert.That(session3, Is.Not.SameAs(session1));
        Assert.That(testSession1.CreatedCount, Is.EqualTo(1));
        Assert.That(testSession1.CloseCount, Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that the same underlying instance of the message producer is returned after
    /// creating a session, creating the producer (A), closing the session, and creating another
    /// producer (B).  Assert that (A)=(B).
    /// </summary>
    [Test]
    public void CachedMessageProducer()
    {
        IConnectionFactory connectionFactory = CreateConnectionFactory();

        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory();
        cachingConnectionFactory.TargetConnectionFactory = connectionFactory;
        IConnection con1 = cachingConnectionFactory.CreateConnection();

        ISession sessionA = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producerA = sessionA.CreateProducer();
        TestMessageProducer tmpA = GetTestMessageProducer(producerA);

        sessionA.Close();

        ISession sessionB = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producerB = sessionB.CreateProducer();
        TestMessageProducer tmpB = GetTestMessageProducer(producerB);

        Assert.That(tmpB, Is.SameAs(tmpA));
    }

    [Test]
    public void CachedMessageProducerTwoRequests()
    {
        IConnectionFactory connectionFactory = CreateConnectionFactory();

        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory();
        cachingConnectionFactory.TargetConnectionFactory = connectionFactory;
        IConnection con1 = cachingConnectionFactory.CreateConnection();

        ISession sessionA = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producerA = sessionA.CreateProducer();
        TestMessageProducer tmpA = GetTestMessageProducer(producerA);

        ISession sessionB = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producerB = sessionB.CreateProducer();
        TestMessageProducer tmpB = GetTestMessageProducer(producerB);

        Assert.That(tmpB, Is.Not.SameAs(tmpA));

        sessionA.Close();

        ISession sessionC = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producerC = sessionC.CreateProducer();
        TestMessageProducer tmpC = GetTestMessageProducer(producerC);

        Assert.That(tmpC, Is.SameAs(tmpA));
    }

#if NETFRAMEWORK
    /// <summary>
    /// Tests that the same underlying instance of the message consumer is returned after
    /// creating a session, creating the consumer (A), closing the session, and creating another
    /// consumer (B).  Assert that (A)=(B).
    /// </summary>
    [Test]
    public void CachedMessageConsumer()
    {
        IConnectionFactory connectionFactory = CreateConnectionFactory();

        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory();
        cachingConnectionFactory.TargetConnectionFactory = connectionFactory;
        IConnection con1 = cachingConnectionFactory.CreateConnection();

        ISession sessionA = con1.CreateSession(AcknowledgementMode.Transactional);
        IDestination destination = new Apache.NMS.ActiveMQ.Commands.ActiveMQQueue("test.dest");
        IMessageConsumer consumerA = sessionA.CreateConsumer(destination);
        TestMessageConsumer tmpA = GetTestMessageConsumer(consumerA);

        sessionA.Close();

        ISession sessionB = con1.CreateSession(AcknowledgementMode.Transactional);
        IMessageConsumer consumerB = sessionB.CreateConsumer(destination);
        TestMessageConsumer tmpB = GetTestMessageConsumer(consumerB);

        Assert.That(tmpB, Is.SameAs(tmpA));
    }
#endif

    [Test]
    public void ASessionCanBeHadWhileACachedOneCloses()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession first = A.Fake<ISession>();
        ISession second = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge))
            .ReturnsNextFromSequence(Task.FromResult(first), Task.FromResult(second));
        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory(connectionFactory);
        cachingConnectionFactory.CreateConnection().CreateSession().Close();
        bool answered = false;
        // A message handler that the close of the session waits for.
        A.CallTo(() => first.CloseAsync()).Invokes(() => answered = Task
            .Run(() => cachingConnectionFactory.CreateConnection().CreateSession())
            .Wait(TimeSpan.FromSeconds(10)));

        // On a thread pool thread, which doesn't keep the test run alive if it hangs.
        Task resetting = Task.Run(cachingConnectionFactory.ResetConnection);

        Assert.That(resetting.Wait(TimeSpan.FromSeconds(30)), Is.True, "ResetConnection() hangs");
        Assert.That(answered, Is.True, "the close and the handler wait for each other");
    }

    [Test]
    public void NoNewSessionOfAClosingConnectionGetsIntoTheCache()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection first = A.Fake<IConnection>();
        IConnection second = A.Fake<IConnection>();
        ISession stale = A.Fake<ISession>();
        ISession fresh = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).ReturnsNextFromSequence(first, second);
        A.CallTo(() => first.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(stale);
        A.CallTo(() => second.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(fresh);
        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory(connectionFactory);
        IConnection old = cachingConnectionFactory.CreateConnection();
        // A message handler that still has the old connection, while that one closes.
        A.CallTo(() => first.Close()).Invokes(() => old.CreateSession().Close());

        Assert.That(Task.Run(cachingConnectionFactory.ResetConnection).Wait(TimeSpan.FromSeconds(30)), Is.True,
            "ResetConnection() hangs");
        ISession session = cachingConnectionFactory.CreateConnection().CreateSession();

        Assert.That(((IDecoratorSession) session).TargetSession, Is.SameAs(fresh));
        A.CallTo(() => stale.CloseAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASessionThatIsClosedAfterAResetIsNotCached()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(target);
        CachingConnectionFactory cachingConnectionFactory = new CachingConnectionFactory(connectionFactory);
        ISession session = cachingConnectionFactory.CreateConnection().CreateSession();

        cachingConnectionFactory.ResetConnection();
        session.Close();

        A.CallTo(() => target.CloseAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASessionThatIsClosedTwiceStaysOpenInTheCache([Values] bool inUsing)
    {
        ISession target = A.Fake<ISession>();
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, target, A.Fake<ISession>());
        ISession session = connection.CreateSession();

        if (inUsing)
        {
            using (session)
            {
                session.Close();
            }
        }
        else
        {
            session.Close();
            session.Close();
        }

        ISession next = connection.CreateSession();
        next.CreateTextMessage();

        Assert.That(((IDecoratorSession) next).TargetSession, Is.SameAs(target));
        A.CallTo(() => target.CloseAsync()).MustNotHaveHappened();
        A.CallTo(() => target.Dispose()).MustNotHaveHappened();
    }

    [Test]
    public void ASecondCloseLeavesTheNextUseOfTheSessionAlone([Values] bool dispose)
    {
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.Transacted).Returns(true);
        ISession other = A.Fake<ISession>();
        IConnection connection = CachingConnection(AcknowledgementMode.Transactional, target, other);
        ISession first = connection.CreateSession(AcknowledgementMode.Transactional);
        first.Close();
        ISession second = connection.CreateSession(AcknowledgementMode.Transactional);
        second.CreateTextMessage();

        if (dispose)
        {
            first.Dispose();
        }
        else
        {
            first.Close();
        }

        A.CallTo(() => target.RollbackAsync()).MustNotHaveHappened();
        A.CallTo(() => target.Dispose()).MustNotHaveHappened();
        ISession third = connection.CreateSession(AcknowledgementMode.Transactional);
        Assert.That(((IDecoratorSession) third).TargetSession, Is.SameAs(other), "the session is still in use");
    }

    [Test]
    public void ASecondCloseDoesNotCacheASessionThatWasClosed()
    {
        ISession cached = A.Fake<ISession>();
        ISession closed = A.Fake<ISession>();
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, cached, closed, A.Fake<ISession>());
        ISession first = connection.CreateSession();
        ISession second = connection.CreateSession();
        first.Close();
        second.Close(); // the cache is full
        connection.CreateSession(); // takes the cached one

        second.Close();

        ISession next = connection.CreateSession();
        Assert.That(((IDecoratorSession) next).TargetSession, Is.Not.SameAs(closed));
        A.CallTo(() => closed.CloseAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void SessionsThatCloseAtOnceDoNotOverfillTheCache()
    {
        ISession slow = A.Fake<ISession>();
        ISession quick = A.Fake<ISession>();
        TaskCompletionSource<bool> rollback = new TaskCompletionSource<bool>();
        A.CallTo(() => slow.Transacted).Returns(true);
        A.CallTo(() => slow.RollbackAsync()).Returns(rollback.Task);
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, slow, quick);
        ISession first = connection.CreateSession();
        ISession second = connection.CreateSession();
        first.CreateTextMessage();

        Task closing = first.CloseAsync(); // waits for the rollback, having found room
        second.Close();
        rollback.SetResult(true);

        Assert.That(closing.Wait(TimeSpan.FromSeconds(10)), Is.True);
        A.CallTo(() => slow.CloseAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ADisposedSessionIsNotUsedAgain()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, A.Fake<ISession>(), A.Fake<ISession>());
        IMessageProducer disposed;
        using (ISession session = connection.CreateSession())
        using (IMessageProducer producer = session.CreateProducer(queue))
        {
            disposed = ((CachedMessageProducer) producer).Target;
        }

        ISession next = connection.CreateSession();

        Assert.That(((CachedMessageProducer) next.CreateProducer(queue)).Target, Is.Not.SameAs(disposed));
    }

    [Test]
    public void ASessionWhoseRollbackFailedIsNotCachedWithoutOne()
    {
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.Transacted).Returns(true);
        A.CallTo(() => target.RollbackAsync())
            .ReturnsNextFromSequence(Task.FromException(new NMSException("rollback")), Task.CompletedTask);
        IConnection connection = CachingConnection(AcknowledgementMode.Transactional, target, A.Fake<ISession>());
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        session.CreateTextMessage();

        Assert.That(() => session.Close(), Throws.InstanceOf<NMSException>());
        session.Close();

        A.CallTo(() => target.RollbackAsync()).MustHaveHappenedTwiceExactly();
        ISession next = connection.CreateSession(AcknowledgementMode.Transactional);
        Assert.That(((IDecoratorSession) next).TargetSession, Is.SameAs(target), "cached once rolled back");
    }

    [Test]
    public void DisposingACachedProducerKeepsTheSharedOneOpen([Values] bool unspecifiedDestination)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync()).Returns(shared);
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer producer = unspecifiedDestination ? session.CreateProducer() : session.CreateProducer(queue);
        producer.DisableMessageID = true;
        producer.DisableMessageTimestamp = true;

        producer.Dispose();

        A.CallTo(() => shared.Dispose()).MustNotHaveHappened();
        A.CallTo(() => shared.Close()).MustNotHaveHappened();
        Assert.That(shared.DisableMessageID, Is.False);
        Assert.That(shared.DisableMessageTimestamp, Is.False);
    }

    [Test]
    public void TheSettingsOfAProducerDoNotReachTheNextUser([Values] bool derived)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        IConnection connection = CachingConnection(derived, AcknowledgementMode.AutoAcknowledge, target);
        ISession session = connection.CreateSession();
        IMessageProducer producer = session.CreateProducer(queue); // not closed
        producer.DisableMessageID = true;
        producer.DisableMessageTimestamp = true;
        producer.Send(message);
        session.Close();

        connection.CreateSession().CreateProducer(queue).Send(message);

        Assert.That(shared.DisableMessageID, Is.False);
        Assert.That(shared.DisableMessageTimestamp, Is.False);
    }

    // Apache.NMS.AMQP, when the broker has no delayed delivery: the getter works and the setter throws.
    [Test]
    public void ADeliveryDelayThatTheProviderRefusesIsRefusedWhereItIsSet()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        A.CallToSet(() => shared.DeliveryDelay).Throws(new NotSupportedException("no delayed delivery"));
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer producer = session.CreateProducer(queue);

        Assert.That(() => { producer.DeliveryDelay = TimeSpan.FromSeconds(5); }, Throws.InstanceOf<NotSupportedException>());

        Assert.That(() => producer.Send(message), Throws.Nothing);
        A.CallTo(() => shared.Send(message)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task EverySendUsesTheSettingsOfItsProducer(
        [Values] bool withDestination, [Values] bool explicitQos, [Values] bool asynchronous)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer first = session.CreateProducer(queue);
        IMessageProducer second = session.CreateProducer(queue);
        first.DisableMessageID = true;
        first.DisableMessageTimestamp = true;
        first.RequestTimeout = TimeSpan.FromSeconds(7);

        await SendWith(first);
        Assert.That((shared.DisableMessageID, shared.DisableMessageTimestamp, shared.RequestTimeout),
            Is.EqualTo((true, true, TimeSpan.FromSeconds(7))));

        await SendWith(second);
        Assert.That((shared.DisableMessageID, shared.DisableMessageTimestamp, shared.RequestTimeout),
            Is.EqualTo((false, false, TimeSpan.Zero)));

        async Task SendWith(IMessageProducer producer)
        {
            const MsgDeliveryMode mode = MsgDeliveryMode.Persistent;
            const MsgPriority priority = MsgPriority.Normal;
            TimeSpan timeToLive = TimeSpan.Zero;
            switch (withDestination, explicitQos, asynchronous)
            {
                case (false, false, false): producer.Send(message); break;
                case (false, true, false): producer.Send(message, mode, priority, timeToLive); break;
                case (true, false, false): producer.Send(queue, message); break;
                case (true, true, false): producer.Send(queue, message, mode, priority, timeToLive); break;
                case (false, false, true): await producer.SendAsync(message); break;
                case (false, true, true): await producer.SendAsync(message, mode, priority, timeToLive); break;
                case (true, false, true): await producer.SendAsync(queue, message); break;
                case (true, true, true): await producer.SendAsync(queue, message, mode, priority, timeToLive); break;
            }
        }
    }

    [Test]
    public void ProducersOfOneSessionSendWithTheirOwnSettings()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        ProducerTransformerDelegate transformer = (_, _, original) => original;
        IMessageProducer shared = A.Fake<IMessageProducer>();
        shared.DeliveryMode = MsgDeliveryMode.Persistent;
        shared.Priority = MsgPriority.Normal;
        shared.ProducerTransformer = null;
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        var sent = new List<(bool, bool, MsgDeliveryMode, MsgPriority, TimeSpan, TimeSpan, ProducerTransformerDelegate)>();
        A.CallTo(() => shared.Send(message)).Invokes(() => sent.Add((shared.DisableMessageID, shared.DisableMessageTimestamp,
            shared.DeliveryMode, shared.Priority, shared.DeliveryDelay, shared.RequestTimeout, shared.ProducerTransformer)));
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer first = session.CreateProducer(queue);
        IMessageProducer second = session.CreateProducer(queue);
        first.DisableMessageID = true;
        first.DisableMessageTimestamp = true;
        first.DeliveryMode = MsgDeliveryMode.NonPersistent;
        first.Priority = MsgPriority.Highest;
        first.DeliveryDelay = TimeSpan.FromSeconds(5);
        first.RequestTimeout = TimeSpan.FromSeconds(7);
        first.ProducerTransformer = transformer;

        first.Send(message);
        second.Send(message);
        first.Send(message);

        var ofFirst = (true, true, MsgDeliveryMode.NonPersistent, MsgPriority.Highest, TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(7), transformer);
        var ofSecond = (false, false, MsgDeliveryMode.Persistent, MsgPriority.Normal, TimeSpan.Zero, TimeSpan.Zero,
            (ProducerTransformerDelegate) null);
        Assert.That(sent, Is.EqualTo(new[] { ofFirst, ofSecond, ofFirst }));
    }

    // ActiveMQ takes the time to live of the producer only when it is passed with the message.
    [Test]
    public async Task AProducerSendsItsOwnTimeToLive([Values] bool withDestination, [Values] bool asynchronous)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer producer = session.CreateProducer(queue);
        producer.DeliveryMode = MsgDeliveryMode.NonPersistent;
        producer.Priority = MsgPriority.Highest;
        producer.TimeToLive = TimeSpan.FromMinutes(1);

        if (asynchronous)
        {
            await (withDestination ? producer.SendAsync(queue, message) : producer.SendAsync(message));
        }
        else if (withDestination)
        {
            producer.Send(queue, message);
        }
        else
        {
            producer.Send(message);
        }

        var send = Fake.GetCalls(shared).Single(call => call.Method.Name.StartsWith("Send", StringComparison.Ordinal));
        Assert.That(send.Method.Name, Is.EqualTo(asynchronous ? "SendAsync" : "Send"));
        Assert.That(send.Arguments.Skip(withDestination ? 2 : 1), Is.EqualTo(new object[]
        {
            MsgDeliveryMode.NonPersistent, MsgPriority.Highest, TimeSpan.FromMinutes(1)
        }));
    }

    // As for a producer of ActiveMQ, which has no delivery delay.
    [Test]
    public void AProducerWithoutSettingsOfItsOwnSendsAsBefore()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        A.CallTo(() => shared.DeliveryDelay).Throws<NotImplementedException>();
        A.CallToSet(() => shared.DeliveryDelay).Throws<NotImplementedException>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer producer = session.CreateProducer(queue);

        producer.Send(message);

        A.CallTo(() => shared.Send(message)).MustHaveHappenedOnceExactly();
        A.CallToSet(() => shared.DeliveryMode).MustNotHaveHappened();
        A.CallToSet(() => shared.Priority).MustNotHaveHappened();
        A.CallToSet(() => shared.TimeToLive).MustNotHaveHappened();
        A.CallToSet(() => shared.RequestTimeout).MustNotHaveHappened();
        A.CallToSet(() => shared.DisableMessageID).MustNotHaveHappened();
        A.CallToSet(() => shared.DisableMessageTimestamp).MustNotHaveHappened();
        A.CallToSet(() => shared.ProducerTransformer).MustNotHaveHappened();
        Assert.That(() => producer.DeliveryDelay, Throws.InstanceOf<NotImplementedException>());
    }

    [Test]
    public void SettingsAreUndoneWhenProducersCloseInTheOrderTheyWereMade()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer first = session.CreateProducer(queue);
        IMessageProducer second = session.CreateProducer(queue);
        first.DisableMessageID = true;
        second.DisableMessageID = true;

        first.Dispose();
        second.Dispose();
        session.Close();

        Assert.That(shared.DisableMessageID, Is.False);
    }

    [Test]
    public void ClosingASessionUndoesSettingsThatTwoProducersChangedCrosswise()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer first = session.CreateProducer(queue);
        IMessageProducer second = session.CreateProducer(queue);
        first.DisableMessageID = true;
        second.DisableMessageTimestamp = true;
        first.DisableMessageTimestamp = true;
        second.DisableMessageID = true;

        session.Close();

        Assert.That(shared.DisableMessageID, Is.False);
        Assert.That(shared.DisableMessageTimestamp, Is.False);
    }

    // Apache.NMS.AMQP throws from the settings of a producer that is closed.
    [Test]
    public void AProducerThatTheProviderClosedDoesNotBreakDisposeOrClose([Values] bool disposeProducer)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageProducer producer = session.CreateProducer(queue);
        producer.DisableMessageID = true;
        A.CallTo(shared).Throws(new IllegalStateException("closed"));

        if (disposeProducer)
        {
            Assert.That(() => producer.Dispose(), Throws.Nothing);
        }
        else
        {
            Assert.That(() => session.Close(), Throws.Nothing);
        }
    }

    [Test]
    public void AProducerClosedLateLeavesTheSettingsOfTheNextUser([Values] bool dispose, [Values] bool derived)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer shared = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(shared);
        IConnection connection = CachingConnection(derived, AcknowledgementMode.AutoAcknowledge, target);
        ISession firstSession = connection.CreateSession();
        IMessageProducer late = firstSession.CreateProducer(queue);
        late.DisableMessageID = true;
        late.DisableMessageTimestamp = true;
        firstSession.Close();
        IMessageProducer next = connection.CreateSession().CreateProducer(queue);
        next.DisableMessageID = true;
        next.DisableMessageTimestamp = true;
        next.Send(A.Fake<IMessage>());

        if (dispose)
        {
            late.Dispose();
        }
        else
        {
            late.Close();
        }

        Assert.That(shared.DisableMessageID, Is.True);
        Assert.That(shared.DisableMessageTimestamp, Is.True);
        A.CallTo(() => shared.Dispose()).MustNotHaveHappened();
    }

    [Test]
    public void ASessionThatReallyClosesClosesItsProducers()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageProducer unspecified = A.Fake<IMessageProducer>();
        IMessageProducer forQueue = A.Fake<IMessageProducer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateProducerAsync()).Returns(unspecified);
        A.CallTo(() => target.CreateProducerAsync(queue)).Returns(forQueue);
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, A.Fake<ISession>(), target);
        ISession cached = connection.CreateSession();
        ISession session = connection.CreateSession();
        session.CreateProducer().Dispose();
        session.CreateProducer(queue).Dispose();
        cached.Close();

        session.Close(); // the cache is full

        A.CallTo(() => unspecified.CloseAsync()).MustHaveHappenedOnceExactly();
        A.CallTo(() => forQueue.CloseAsync()).MustHaveHappenedOnceExactly();
        A.CallTo(() => target.CloseAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ADisposedConsumerIsClosedAndTheNextCallGetsANewOne()
    {
        IQueue queue = A.Fake<IQueue>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).ReturnsLazily(() => A.Fake<IMessageConsumer>());
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageConsumer first = session.CreateConsumer(queue);
        IMessageConsumer disposed = ((CachedMessageConsumer) first).Target;

        first.Dispose();
        IMessageConsumer second = ((CachedMessageConsumer) session.CreateConsumer(queue)).Target;

        A.CallTo(() => disposed.Dispose()).MustHaveHappenedOnceExactly();
        Assert.That(second, Is.Not.SameAs(disposed));

        first.Dispose(); // again, when there is another one for the destination

        Assert.That(((CachedMessageConsumer) session.CreateConsumer(queue)).Target, Is.SameAs(second));
        A.CallTo(() => second.Dispose()).MustNotHaveHappened();
    }

    [Test]
    public void AConsumerDisposedAfterItsSessionWasClosedStaysForTheNextUser([Values] bool derived)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageConsumer shared = A.Fake<IMessageConsumer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).Returns(shared);
        IConnection connection = CachingConnection(derived, AcknowledgementMode.AutoAcknowledge, target);
        ISession firstSession = connection.CreateSession();
        IMessageConsumer late = firstSession.CreateConsumer(queue);
        firstSession.Close();
        ISession nextSession = connection.CreateSession();
        nextSession.CreateConsumer(queue);

        late.Dispose();

        A.CallTo(() => shared.Dispose()).MustNotHaveHappened();
        nextSession.CreateConsumer(queue);
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASubscriberCanBeDisposedWhileItsSessionClosesIt()
    {
        ITopic topic = A.Fake<ITopic>();
        IMessageConsumer shared = A.Fake<IMessageConsumer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateDurableConsumerAsync(topic, "name", null, false)).Returns(shared);
        ISession session = CachingConnection(AcknowledgementMode.AutoAcknowledge, target).CreateSession();
        IMessageConsumer consumer = session.CreateDurableConsumer(topic, "name");
        // A message handler that the close of the subscriber waits for.
        A.CallTo(() => shared.CloseAsync()).Invokes(() => consumer.Dispose()).Returns(Task.CompletedTask);

        Assert.That(() => session.Close(), Throws.Nothing);
    }

    // A connection of a CachingConnectionFactory that caches one session, whose sessions are the given ones.
    // The next user of the session commits: what the one before did since its last commit must be gone by then.
    [Test]
    public async Task WhatIsSentAfterACommitIsRolledBack(
        [Values] bool withDestination, [Values] bool explicitQos, [Values] bool asynchronous)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        var (connection, target, done) = TransactedSession();
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producer = session.CreateProducer(queue);
        producer.Send(message);
        session.Commit();

        const MsgDeliveryMode mode = MsgDeliveryMode.Persistent;
        const MsgPriority priority = MsgPriority.Normal;
        TimeSpan timeToLive = TimeSpan.Zero;
        switch (withDestination, explicitQos, asynchronous)
        {
            case (false, false, false): producer.Send(message); break;
            case (false, true, false): producer.Send(message, mode, priority, timeToLive); break;
            case (true, false, false): producer.Send(queue, message); break;
            case (true, true, false): producer.Send(queue, message, mode, priority, timeToLive); break;
            case (false, false, true): await producer.SendAsync(message); break;
            case (false, true, true): await producer.SendAsync(message, mode, priority, timeToLive); break;
            case (true, false, true): await producer.SendAsync(queue, message); break;
            case (true, true, true): await producer.SendAsync(queue, message, mode, priority, timeToLive); break;
        }

        session.Close();
        connection.CreateSession(AcknowledgementMode.Transactional).Commit();

        Assert.That(done, Is.EqualTo(new[] { "commit", "rollback", "commit" }));
    }

    [Test]
    public async Task WhatIsReceivedAfterACommitIsRolledBack(
        [Values("Receive", "ReceiveWithTimeout", "ReceiveNoWait", "ReceiveAsync", "ReceiveAsyncWithTimeout")] string receive)
    {
        IQueue queue = A.Fake<IQueue>();
        var (connection, target, done) = TransactedSession();
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageConsumer consumer = session.CreateConsumer(queue);
        session.Commit();

        switch (receive)
        {
            case "Receive": consumer.Receive(); break;
            case "ReceiveWithTimeout": consumer.Receive(TimeSpan.FromSeconds(1)); break;
            case "ReceiveNoWait": consumer.ReceiveNoWait(); break;
            case "ReceiveAsync": await consumer.ReceiveAsync(); break;
            default: await consumer.ReceiveAsync(TimeSpan.FromSeconds(1)); break;
        }

        session.Close();
        connection.CreateSession(AcknowledgementMode.Transactional).Commit();

        Assert.That(done, Is.EqualTo(new[] { "commit", "rollback", "commit" }));
    }

    // What its listener would get once the session is in the cache could only end in the next user's transaction.
    [Test]
    public void AListeningConsumerOfATransactedSessionIsClosedBeforeTheRollback([Values] bool asynchronous)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageConsumer listening = A.Fake<IMessageConsumer>();
        var (connection, target, done) = TransactedSession();
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).Returns(listening);
        A.CallTo(() => listening.CloseAsync()).Invokes(() => done.Add("close consumer"));
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageConsumer consumer = session.CreateConsumer(queue);
        if (asynchronous)
        {
            consumer.AsyncListener += delegate { return Task.CompletedTask; };
        }
        else
        {
            consumer.Listener += delegate { };
        }

        session.Commit();
        session.Close();

        ISession next = connection.CreateSession(AcknowledgementMode.Transactional);
        next.CreateConsumer(queue);
        next.Commit();
        next.Close();

        Assert.That(done, Is.EqualTo(new[] { "commit", "close consumer", "rollback", "commit" }));
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).MustHaveHappenedTwiceExactly();
    }

    [Test]
    public void AListeningConsumerOfASessionThatIsNotTransactedStaysInTheCache()
    {
        IQueue queue = A.Fake<IQueue>();
        IMessageConsumer listening = A.Fake<IMessageConsumer>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).Returns(listening);
        IConnection connection = CachingConnection(AcknowledgementMode.AutoAcknowledge, target);
        ISession session = connection.CreateSession(AcknowledgementMode.AutoAcknowledge);
        session.CreateConsumer(queue).Listener += delegate { };

        session.Close();
        connection.CreateSession(AcknowledgementMode.AutoAcknowledge).CreateConsumer(queue);

        A.CallTo(() => listening.CloseAsync()).MustNotHaveHappened();
        A.CallTo(() => target.CreateConsumerAsync(queue, null, false)).MustHaveHappenedOnceExactly();
    }

    // A disposed session doesn't go back to the cache: the provider rolls back what it had not committed.
    [Test]
    public void ADisposedSessionIsNotCommittedByTheNextUser([Values("Send", "Receive", "Listen")] string use)
    {
        IQueue queue = A.Fake<IQueue>();
        var (connection, target, done) = TransactedSession();
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producer = session.CreateProducer(queue);
        IMessageConsumer consumer = session.CreateConsumer(queue);
        session.Commit();
        switch (use)
        {
            case "Send": producer.Send(A.Fake<IMessage>()); break;
            case "Receive": consumer.Receive(); break;
            default: consumer.Listener += delegate { }; break;
        }

        session.Dispose();
        connection.CreateSession(AcknowledgementMode.Transactional).Commit();

        Assert.That(done, Is.EqualTo(new[] { "commit", "dispose" }));
    }

    [Test]
    public void ACommitLeavesNothingToRollBack()
    {
        IQueue queue = A.Fake<IQueue>();
        var (connection, target, done) = TransactedSession();
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageProducer producer = session.CreateProducer(queue);
        IMessageConsumer consumer = session.CreateConsumer(queue);
        producer.Send(A.Fake<IMessage>());
        consumer.Receive();
        session.Commit();

        session.Close();

        Assert.That(done, Is.EqualTo(new[] { "commit" }));
    }

    [Test]
    public void ACommitOrRollbackThatFailedIsRolledBackAtClose([Values("Commit", "CommitAsync", "Rollback")] string end)
    {
        IQueue queue = A.Fake<IQueue>();
        var (connection, target, done) = TransactedSession();
        A.CallTo(() => target.Commit()).Throws(new NMSException("commit"));
        A.CallTo(() => target.CommitAsync()).Returns(Task.FromException(new NMSException("commit")));
        A.CallTo(() => target.Rollback()).Throws(new NMSException("rollback"));
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        session.CreateProducer(queue).Send(A.Fake<IMessage>());

        Assert.That(async () =>
        {
            switch (end)
            {
                case "Commit": session.Commit(); break;
                case "CommitAsync": await session.CommitAsync(); break;
                default: session.Rollback(); break;
            }
        }, Throws.InstanceOf<NMSException>());
        session.Close();

        A.CallTo(() => target.RollbackAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void WhatADisposedListeningConsumerHadReceivedIsRolledBack([Values] bool commitAfterDispose)
    {
        IQueue queue = A.Fake<IQueue>();
        var (connection, target, done) = TransactedSession();
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        IMessageConsumer consumer = session.CreateConsumer(queue);
        consumer.Listener += delegate { };
        session.Commit();

        consumer.Dispose();
        if (commitAfterDispose)
        {
            session.Commit();
        }

        session.Close();

        Assert.That(done, Is.EqualTo(commitAfterDispose ? new[] { "commit", "commit" } : new[] { "commit", "rollback" }));
    }

    // What it receives until it is closed is rolled back too.
    [Test]
    public void ASubscriberIsClosedBeforeTheRollback()
    {
        ITopic topic = A.Fake<ITopic>();
        IMessageConsumer subscriber = A.Fake<IMessageConsumer>();
        var (connection, target, done) = TransactedSession();
        A.CallTo(() => target.CreateDurableConsumerAsync(topic, "name", null, false)).Returns(subscriber);
        A.CallTo(() => subscriber.CloseAsync()).Invokes(() => done.Add("close subscriber"));
        ISession session = connection.CreateSession(AcknowledgementMode.Transactional);
        session.CreateDurableConsumer(topic, "name").Listener += delegate { };

        session.Close();

        Assert.That(done, Is.EqualTo(new[] { "close subscriber", "rollback" }));
    }

    // The session hands out the target's own producer or consumer then, and doesn't see what it does.
    [Test]
    public void WhatIsNotCachedIsRolledBackAfterACommit([Values] bool producer)
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection targetConnection = A.Fake<IConnection>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(targetConnection);
        A.CallTo(() => targetConnection.CreateSessionAsync(AcknowledgementMode.Transactional)).Returns(target);
        A.CallTo(() => target.Transacted).Returns(true);
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory)
        {
            CacheProducers = false,
            CacheConsumers = false
        };
        ISession session = ccf.CreateConnection().CreateSession(AcknowledgementMode.Transactional);
        if (producer)
        {
            IMessageProducer uncached = session.CreateProducer(queue);
            session.Commit();
            uncached.Send(A.Fake<IMessage>());
        }
        else
        {
            IMessageConsumer uncached = session.CreateConsumer(queue);
            session.Commit();
            uncached.Receive();
        }

        session.Close();

        A.CallTo(() => target.RollbackAsync()).MustHaveHappenedOnceExactly();
    }

    // A transacted session and what is done with it, in order. There is a second one to give out once it is gone.
    private static (IConnection, ISession, List<string>) TransactedSession()
    {
        List<string> done = new List<string>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.Transacted).Returns(true);
        A.CallTo(() => target.Commit()).Invokes(() => done.Add("commit"));
        A.CallTo(() => target.RollbackAsync()).Invokes(() => done.Add("rollback"));
        A.CallTo(() => target.Dispose()).Invokes(() => done.Add("dispose"));
        IConnection connection = CachingConnection(AcknowledgementMode.Transactional, target, A.Fake<ISession>());
        return (connection, target, done);
    }

    private static IConnection CachingConnection(AcknowledgementMode mode, params ISession[] sessions)
    {
        return CachingConnection(false, mode, sessions);
    }

    // With derived, its cached sessions are of a subclass of CachedSession, which goes back to the cache itself.
    private static IConnection CachingConnection(bool derived, AcknowledgementMode mode, params ISession[] sessions)
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(mode))
            .ReturnsNextFromSequence(sessions.Select(session => Task.FromResult(session)).ToArray());
        CachingConnectionFactory cachingConnectionFactory = derived
            ? new DerivedSessionConnectionFactory(connectionFactory)
            : new CachingConnectionFactory(connectionFactory);
        cachingConnectionFactory.SessionCacheSize = 1;
        return cachingConnectionFactory.CreateConnection();
    }

    private IConnectionFactory CreateConnectionFactory()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = new TestConnection();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();
        return connectionFactory;
    }

    private static TestMessageConsumer GetTestMessageConsumer(IMessageConsumer consumer)
    {
        CachedMessageConsumer cmp1 = consumer as CachedMessageConsumer;
        Assert.That(cmp1, Is.Not.Null);
        TestMessageConsumer tmp1 = cmp1.Target as TestMessageConsumer;
        Assert.That(tmp1, Is.Not.Null);
        return tmp1;
    }

    private static TestMessageProducer GetTestMessageProducer(IMessageProducer producer1)
    {
        CachedMessageProducer cmp1 = producer1 as CachedMessageProducer;
        Assert.That(cmp1, Is.Not.Null);
        TestMessageProducer tmp1 = cmp1.Target as TestMessageProducer;
        Assert.That(tmp1, Is.Not.Null);
        return tmp1;
    }

    private sealed class DerivedSessionConnectionFactory : CachingConnectionFactory
    {
        public DerivedSessionConnectionFactory(IConnectionFactory targetConnectionFactory) : base(targetConnectionFactory)
        {
        }

        protected override ISession GetCachedSessionWrapper(ISession targetSession, List<ISession> sessionList)
        {
            return new DerivedSession(targetSession, sessionList, this);
        }
    }

    private sealed class DerivedSession : CachedSession
    {
        public DerivedSession(ISession targetSession, List<ISession> sessionList, CachingConnectionFactory ccf)
            : base(targetSession, sessionList, ccf)
        {
        }
    }
}
