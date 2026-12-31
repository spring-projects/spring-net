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
    public void ADisposedProducerIsNotUsedAgain()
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

    // A connection of a CachingConnectionFactory that caches one session, whose sessions are the given ones.
    private static IConnection CachingConnection(AcknowledgementMode mode, params ISession[] sessions)
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(mode))
            .ReturnsNextFromSequence(sessions.Select(session => Task.FromResult(session)).ToArray());
        return new CachingConnectionFactory(connectionFactory) { SessionCacheSize = 1 }.CreateConnection();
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
}
