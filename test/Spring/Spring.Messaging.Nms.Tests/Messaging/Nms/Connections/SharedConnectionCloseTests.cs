/*
 * Copyright © 2002-2027 the original author or authors.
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
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Listener;
using Spring.Messaging.Nms.Support;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// The shared connection of a <see cref="SingleConnectionFactory"/> and its sessions: ActiveMQ can hang for ever when
/// both are closed at the same time.
/// </summary>
[TestFixture]
public class SharedConnectionCloseTests
{
    public enum Way
    {
        NmsUtils,
        NmsUtilsAsync,
        Context,
        ContextAsync,
        CachedSession,
        Wrapper
    }

    // Shorter than the time that the library waits for a close, so that a call that passes within it didn't wait.
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    // Long enough for a close that nothing holds back.
    private static readonly TimeSpan s_silence = TimeSpan.FromMilliseconds(500);

    [Test]
    public void TheConnectionIsClosedOnlyAfterARunningSessionCloseHasReturned([Values] Way way)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        OnClose(session, () =>
        {
            entered.Set();
            release.Wait();
        });
        (SingleConnectionFactory factory, Action close) = SessionToClose(way, connection, session);
        Task closing = Start(close);
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task disposing = Start(factory.Dispose);

        Assert.That(disposing.Wait(s_silence), Is.False);
        A.CallTo(() => connection.Close()).MustNotHaveHappened();

        release.Release();
        Assert.That(Task.WaitAll(new[] { closing, disposing }, s_timeout), Is.True);
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASessionIsClosedOnlyAfterTheRunningCloseOfItsConnectionHasReturned([Values] Way way)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        int closes = 0;
        OnClose(session, () => Interlocked.Increment(ref closes));
        A.CallTo(() => connection.Close()).Invokes(() =>
        {
            entered.Set();
            release.Wait();
        });
        (SingleConnectionFactory factory, Action close) = SessionToClose(way, connection, session);
        Task disposing = Start(factory.Dispose);
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task closing = Start(close);

        Assert.That(closing.Wait(s_silence), Is.False);
        Assert.That(Volatile.Read(ref closes), Is.Zero);

        release.Release();
        Assert.That(Task.WaitAll(new[] { closing, disposing }, s_timeout), Is.True);
        Assert.That(closes, Is.EqualTo(1));
    }

    [Test]
    public void ASessionCanBeClosedWhileTheConnectionCloseWaitsForAnother()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession slow = A.Fake<ISession>();
        ISession other = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).ReturnsNextFromSequence(slow, other);
        OnClose(slow, () =>
        {
            entered.Set();
            release.Wait();
        });
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        ISession first = factory.CreateConnection().CreateSession();
        ISession second = factory.CreateConnection().CreateSession();
        Task closing = Start(() => NmsUtils.CloseSession(first));
        Assert.That(entered.Wait(s_timeout), Is.True);
        Task disposing = Start(factory.Dispose);
        Assert.That(disposing.Wait(s_silence), Is.False);

        // The handler that the first close waits for can close this one, as by stopping another container.
        Assert.That(Start(() => NmsUtils.CloseSession(second)).Wait(s_timeout), Is.True);

        release.Release();
        Assert.That(Task.WaitAll(new[] { closing, disposing }, s_timeout), Is.True);
    }

    [Test]
    public void ASessionCanBeClosedWhileTheConnectionIsStopped()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        IConnection shared = factory.CreateConnection();
        shared.Start();
        ISession open = shared.CreateSession();
        bool closed = false;

        // AMQP's Stop() waits for the handlers, and one of them can be closing a session.
        A.CallTo(() => connection.Stop()).Invokes(() => closed = Start(() => NmsUtils.CloseSession(open)).Wait(s_timeout));

        Assert.That(Start(factory.Dispose).Wait(s_timeout + s_timeout), Is.True);
        Assert.That(closed, Is.True);
    }

    [Test]
    public void AHandlerCanResetTheFactoryWhileItsSessionIsClosed()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim closing = new ManualResetEventSlim();
        using ManualResetEventSlim handled = new ManualResetEventSlim();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        SimpleMessageListenerContainerTests.SimpleMessageConsumer consumer = new SimpleMessageListenerContainerTests.SimpleMessageConsumer();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.CreateConsumer(A<IDestination>._, A<string>._)).Returns(consumer);

        // AMQP's close of a session waits for the handler that is at work on it.
        OnClose(session, () =>
        {
            closing.Set();
            handled.Wait(TimeSpan.FromSeconds(60));
        });
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        bool reset = false;
        IMessageListener handler = A.Fake<IMessageListener>();
        A.CallTo(() => handler.OnMessage(A<IMessage>._)).Invokes(() =>
        {
            entered.Set();
            closing.Wait(s_timeout);
            reset = Start(factory.ResetConnection).Wait(s_timeout);
            handled.Set();
        });
        SimpleMessageListenerContainer container = new SimpleMessageListenerContainer();
        container.ConnectionFactory = factory;
        container.DestinationName = "queue";
        container.MessageListener = handler;
        container.AfterPropertiesSet();

        Task handling = Start(() => consumer.SendMessage(A.Fake<ITextMessage>()));
        Assert.That(entered.Wait(s_timeout), Is.True);
        Task stopping = Start(container.Stop);

        Assert.That(Task.WaitAll(new[] { handling, stopping }, s_timeout + s_timeout), Is.True);
        Assert.That(reset, Is.True);
        container.Dispose();
    }

    // Such as the reader thread of a connection that a handler has created, which reports what goes wrong with it.
    [Test]
    public void WorkThatAHandlerLeftBehindWaitsForASessionCloseAsAnyOther()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        using Latch returned = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession handling = A.Fake<ISession>();
        ISession other = A.Fake<ISession>();
        SimpleMessageListenerContainerTests.SimpleMessageConsumer consumer = new SimpleMessageListenerContainerTests.SimpleMessageConsumer();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).ReturnsNextFromSequence(handling, other);
        A.CallTo(() => handling.CreateConsumer(A<IDestination>._, A<string>._)).Returns(consumer);
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        Task leftBehind = null;
        IMessageListener handler = A.Fake<IMessageListener>();
        A.CallTo(() => handler.OnMessage(A<IMessage>._)).Invokes(() => leftBehind = Start(() =>
        {
            returned.Wait();
            factory.ResetConnection();
        }));
        using SimpleMessageListenerContainer container = new SimpleMessageListenerContainer();
        container.ConnectionFactory = factory;
        container.DestinationName = "queue";
        container.MessageListener = handler;
        container.AfterPropertiesSet();
        ISession open = factory.CreateConnection().CreateSession();
        OnClose(other, () =>
        {
            entered.Set();
            release.Wait();
        });
        Task closing = Start(() => NmsUtils.CloseSession(open));
        Assert.That(entered.Wait(s_timeout), Is.True);
        consumer.SendMessage(A.Fake<ITextMessage>());

        returned.Release();

        Assert.That(leftBehind.Wait(s_silence), Is.False);
        A.CallTo(() => connection.Close()).MustNotHaveHappened();
        release.Release();
        Assert.That(Task.WaitAll(new[] { closing, leftBehind }, s_timeout), Is.True);
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void TheFactoryCanBeResetFromWithinTheCloseOfASession()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        ISession open = factory.CreateConnection().CreateSession();
        A.CallTo(() => session.Close()).Invokes(factory.ResetConnection);

        Assert.That(Start(() => NmsUtils.CloseSession(open)).Wait(s_timeout), Is.True);

        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASessionCanBeClosedFromWithinTheCloseOfTheConnection()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        ISession open = factory.CreateConnection().CreateSession();
        A.CallTo(() => connection.Close()).Invokes(() => NmsUtils.CloseSession(open));

        Assert.That(Start(factory.Dispose).Wait(s_timeout), Is.True);

        A.CallTo(() => session.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ASessionCloseThatFailsDoesNotHoldTheConnectionBack()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.Close()).Throws(new NMSException("broken"));
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        NmsUtils.CloseSession(factory.CreateConnection().CreateSession());

        Assert.That(Start(factory.Dispose).Wait(s_timeout), Is.True);

        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AWrapperThatDoesNotSayWhatItWrapsIsClosedAllTheSame()
    {
        IDecoratorSession wrapper = A.Fake<IDecoratorSession>();
        A.CallTo(() => wrapper.TargetSession).Returns((ISession) null);

        NmsUtils.CloseSession(wrapper);

        A.CallTo(() => wrapper.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void TheConnectionIsClosedAllTheSameWhenASessionCloseDoesNotReturn()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        OnClose(session, () =>
        {
            entered.Set();
            release.Wait();
        });
        (SingleConnectionFactory factory, Action close) = SessionToClose(Way.NmsUtils, connection, session);
        SetLimit(connection, TimeSpan.FromMilliseconds(100));
        Task closing = Start(close);
        Assert.That(entered.Wait(s_timeout), Is.True);

        Assert.That(Start(factory.Dispose).Wait(s_timeout), Is.True);

        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
        release.Release();
        Assert.That(closing.Wait(s_timeout), Is.True);
    }

    [Test]
    public void ASessionIsClosedAllTheSameWhenTheConnectionCloseDoesNotReturn([Values(Way.NmsUtils, Way.NmsUtilsAsync)] Way way)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using Latch release = new Latch();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.Close()).Invokes(() =>
        {
            entered.Set();
            release.Wait();
        });
        (SingleConnectionFactory factory, Action close) = SessionToClose(way, connection, session);
        SetLimit(connection, TimeSpan.FromMilliseconds(100));
        Task disposing = Start(factory.Dispose);
        Assert.That(entered.Wait(s_timeout), Is.True);

        Assert.That(Start(close).Wait(s_timeout), Is.True);

        release.Release();
        Assert.That(disposing.Wait(s_timeout), Is.True);
    }

    // The gate is internal, and its limit is too long for a test.
    private static void SetLimit(IConnection connection, TimeSpan limit)
    {
        Type gate = typeof(SingleConnectionFactory).Assembly.GetType("Spring.Messaging.Nms.Connections.ConnectionCloseGate", true);
        object ofConnection = gate.GetMethod("Of").Invoke(null, new object[] { connection });
        gate.GetProperty("Limit").SetValue(ofConnection, limit);
    }

    // On a thread of its own: one of the thread pool may not start in time, and then nothing would have been tried.
    private static Task Start(Action action) => Task.Factory.StartNew(action, TaskCreationOptions.LongRunning);

    private static void OnClose(ISession session, Action action)
    {
        A.CallTo(() => session.Close()).Invokes(action);
        A.CallTo(() => session.CloseAsync()).ReturnsLazily(() =>
        {
            action();
            return Task.CompletedTask;
        });
    }

    // A session of a shared connection, open, and what closes it for good in the given way.
    private static (SingleConnectionFactory, Action) SessionToClose(Way way, IConnection connection, ISession session)
    {
        if (way == Way.CachedSession)
        {
            // Only one session fits into the cache, so that the second one is closed.
            A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge))
                .ReturnsNextFromSequence(Task.FromResult(A.Fake<ISession>()), Task.FromResult(session));
            CachingConnectionFactory caching = new CachingConnectionFactory { SessionCacheSize = 1 };
            IConnectionFactory target = A.Fake<IConnectionFactory>();
            A.CallTo(() => target.CreateConnection()).Returns(connection);
            caching.TargetConnectionFactory = target;
            ISession kept = caching.CreateConnection().CreateSession();
            ISession surplus = caching.CreateConnection().CreateSession();
            kept.Close();
            return (caching, surplus.Close);
        }

        A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(Task.FromResult(session));
        SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        switch (way)
        {
            case Way.NmsUtils:
                ISession open = factory.CreateConnection().CreateSession();
                return (factory, () => NmsUtils.CloseSession(open));
            case Way.Wrapper:
                // A wrapper of the application's own, around a session that the shared connection has made.
                IDecoratorSession wrapper = A.Fake<IDecoratorSession>();
                A.CallTo(() => wrapper.TargetSession).Returns(session);
                A.CallTo(() => wrapper.Close()).Invokes(() => session.Close());
                A.CallTo(() => connection.CreateSession(AcknowledgementMode.AutoAcknowledge)).Returns(wrapper);
                ISession wrapped = factory.CreateConnection().CreateSession();
                return (factory, () => NmsUtils.CloseSession(wrapped));
            case Way.NmsUtilsAsync:
                ISession openAsync = factory.CreateConnection().CreateSession();
                return (factory, () => NmsUtilsAsync.CloseSession(openAsync).GetAwaiter().GetResult());
            default:
                INMSContext context = factory.CreateContext();
                context.CreateTextMessage();
                return way == Way.Context
                    ? (factory, context.Close)
                    : (factory, () => context.CloseAsync().GetAwaiter().GetResult());
        }
    }

    // Holds calls back until it is released, at the latest when the test ends, so that no thread stays behind.
    private sealed class Latch : IDisposable
    {
        private readonly ManualResetEventSlim released = new ManualResetEventSlim();

        public void Release() => released.Set();

        public void Wait() => released.Wait(TimeSpan.FromSeconds(60));

        public void Dispose() => released.Set();
    }
}
