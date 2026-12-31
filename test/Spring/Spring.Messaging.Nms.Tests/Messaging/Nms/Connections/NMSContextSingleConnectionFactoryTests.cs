// /*
//  * Copyright 2022 the original author or authors.
//  *
//  * Licensed under the Apache License, Version 2.0 (the "License");
//  * you may not use this file except in compliance with the License.
//  * You may obtain a copy of the License at
//  *
//  *      http://www.apache.org/licenses/LICENSE-2.0
//  *
//  * Unless required by applicable law or agreed to in writing, software
//  * distributed under the License is distributed on an "AS IS" BASIS,
//  * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  * See the License for the specific language governing permissions and
//  * limitations under the License.
//  */

using Apache.NMS;
using FakeItEasy;
using NUnit.Framework;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// Adapted NMSContext based version of SingleConnectionFactoryTest
/// </summary>
/// <see cref="SingleConnectionFactoryTests"/>
[TestFixture]
public class NMSContextSingleConnectionFactoryTests
{
    [TestCaseSource(nameof(ConsumerMethods))]
    public async Task AConsumerCanBeTheFirstThingAContextCreates(string sessionMethod, int arguments, Func<INMSContext, Task<INMSConsumer>> createConsumer)
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        using INMSContext context = new SingleConnectionFactory(connection).CreateContext();

        INMSConsumer consumer = await createConsumer(context);

        Assert.That(consumer, Is.Not.Null);
        var call = Fake.GetCalls(session).Single();
        Assert.That(call.Method.Name, Is.EqualTo(sessionMethod));
        Assert.That(call.Arguments.Count, Is.EqualTo(arguments));
    }

    [Test]
    public void AConsumerBelongsToTheSessionOfTheContextsProducer()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        using INMSContext context = new SingleConnectionFactory(connection).CreateContext();

        IQueue queue = A.Fake<IQueue>();

        context.CreateConsumer(queue);
        context.CreateProducer();

        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustHaveHappenedOnceExactly();
        A.CallTo(() => session.CreateConsumer(queue)).MustHaveHappenedOnceExactly();
        A.CallTo(() => session.CreateProducer()).MustHaveHappenedOnceExactly();
    }

    [TestCaseSource(nameof(AsyncMethods))]
    public async Task AnAsyncMethodReturnsBeforeTheSessionIsOpen(Func<INMSContext, Task> method)
    {
        IConnection connection = A.Fake<IConnection>();
        TaskCompletionSource<ISession> opening = new TaskCompletionSource<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(opening.Task);
        using INMSContext context = new SingleConnectionFactory(connection).CreateContext();

        Task call = null;
        bool returned = Task.Run(() => { call = method(context); }).Wait(TimeSpan.FromSeconds(5));
        opening.SetResult(A.Fake<ISession>());

        Assert.That(returned, Is.True, "the call blocked until the session was open");
        await call;
    }

    // ActiveMQ acknowledges a message when its consumer is closed just before the listener gets it, while closing the
    // session lets it finish that message first. So the session with a listener does not go to the cache.
    [Test]
    public async Task ASessionWithAListenerIsClosedWithItsContext(
        [Values("Dispose", "Close", "CloseAsync")] string end, [Values] bool asynchronousListener)
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge))
            .ReturnsNextFromSequence(Task.FromResult(session), Task.FromResult(A.Fake<ISession>()));
        A.CallTo(() => session.CreateConsumerAsync(queue, null, false)).Returns(consumer);
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);
        INMSContext context = ccf.CreateContext();
        INMSConsumer listening = context.CreateConsumer(queue);
        if (asynchronousListener)
        {
            listening.AsyncListener += delegate { return Task.CompletedTask; };
        }
        else
        {
            listening.Listener += delegate { };
        }

        await End(context, end);

        A.CallTo(session).Where(call => call.Method.Name == (end == "CloseAsync" ? "CloseAsync" : "Close"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(consumer).Where(call => call.Method.Name == "Dispose" || call.Method.Name.StartsWith("Close", StringComparison.Ordinal))
            .MustNotHaveHappened();
        using INMSContext next = ccf.CreateContext();
        next.CreateTextMessage();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustHaveHappenedTwiceExactly();
    }

    [Test]
    public async Task ASessionThatIsNotCachedClosesItsConsumers(
        [Values("Dispose", "Close", "CloseAsync")] string end, [Values] bool withListener)
    {
        IQueue queue = A.Fake<IQueue>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.CreateConsumer(queue)).Returns(consumer);
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        INMSConsumer created = context.CreateConsumer(queue);
        if (withListener)
        {
            created.Listener += delegate { };
        }

        await End(context, end);

        A.CallTo(session).Where(call => call.Method.Name == (end == "CloseAsync" ? "CloseAsync" : "Close"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(consumer).Where(call => call.Method.Name == "Dispose" || call.Method.Name.StartsWith("Close", StringComparison.Ordinal))
            .MustNotHaveHappened();
    }

    // Closing the session of an ActiveMQ context waits for its handler, which has to be able to finish its work.
    [Test]
    public async Task AHandlerCanUseItsContextWhileTheSessionCloses(
        [Values("Dispose", "Close", "CloseAsync")] string end, [Values] bool caching)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional)).Returns(session);
        SingleConnectionFactory factory = caching ? new CachingConnectionFactory(connectionFactory) : new SingleConnectionFactory(connection);
        INMSContext context = factory.CreateContext(AcknowledgementMode.Transactional);
        INMSProducer producer = context.CreateProducer();
        context.CreateConsumer(queue).Listener += delegate { };

        bool answered = false;
        Exception failure = null;
        Exception refused = null;
        void Handler() => answered = Task.Run(() =>
        {
            try
            {
                producer.Send(queue, message);
                context.CreateTextMessage();
                context.Commit();
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            try
            {
                context.CreateConsumer(queue);
            }
            catch (Exception ex)
            {
                refused = ex;
            }
        }).Wait(TimeSpan.FromSeconds(5));

        A.CallTo(() => session.Close()).Invokes(() => Handler());
        A.CallTo(() => session.CloseAsync()).Invokes(() => Handler()).Returns(Task.CompletedTask);

        await End(context, end);

        Assert.That(answered, Is.True);
        Assert.That(failure, Is.Null);
        Assert.That(refused, Is.InstanceOf<IllegalStateException>());
        A.CallTo(() => session.CommitAsync()).MustHaveHappenedOnceExactly();
        Assert.That(() => context.Commit(), Throws.InstanceOf<IllegalStateException>());
    }

    // It can have been given to another caller by then.
    [Test]
    public void ASessionOnItsWayToTheCacheIsNotHandedOut()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional)).Returns(session);
        A.CallTo(() => session.Transacted).Returns(true);
        INMSContext context = new CachingConnectionFactory(connectionFactory).CreateContext(AcknowledgementMode.Transactional);
        context.CreateProducer();
        Exception refused = null;
        A.CallTo(() => session.RollbackAsync()).Invokes(() =>
        {
            try
            {
                context.Commit();
            }
            catch (Exception ex)
            {
                refused = ex;
            }
        });

        context.Close();

        Assert.That(refused, Is.InstanceOf<IllegalStateException>());
        A.CallTo(() => session.CommitAsync()).MustNotHaveHappened();
    }

    // As AMQP does it when a handler closes its own context: the listener goes on until another Close() succeeds.
    [Test]
    public async Task ASessionThatCouldNotBeClosedIsClosedByTheNextClose([Values("Dispose", "Close", "CloseAsync")] string first)
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        if (first == "CloseAsync")
        {
            A.CallTo(() => session.CloseAsync()).Returns(Task.FromException(new NMSException("busy"))).Once();
        }
        else
        {
            A.CallTo(() => session.Close()).Throws(new NMSException("busy")).Once();
        }

        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        context.CreateTextMessage();

        if (first == "Dispose")
        {
            context.Dispose();
        }
        else
        {
            Assert.That(async () => await End(context, first), Throws.InstanceOf<NMSException>());
        }

        context.CreateTextMessage();
        context.Close();
        context.Close();

        A.CallTo(() => session.Close()).MustHaveHappened(first == "CloseAsync" ? 1 : 2, Times.Exactly);
        Assert.That(() => context.CreateTextMessage(), Throws.InstanceOf<IllegalStateException>());
    }

    [Test]
    public async Task ASessionThatCannotGoBackToTheCacheIsClosed([Values("Dispose", "Close", "CloseAsync")] string end)
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional))
            .ReturnsNextFromSequence(Task.FromResult(session), Task.FromResult(A.Fake<ISession>()));
        A.CallTo(() => session.Transacted).Returns(true);
        A.CallTo(() => session.RollbackAsync()).Returns(Task.FromException(new NMSException("rollback")));
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);
        INMSContext context = ccf.CreateContext(AcknowledgementMode.Transactional);
        context.CreateProducer();

        if (end == "Dispose")
        {
            context.Dispose();
        }
        else
        {
            Assert.That(async () => await End(context, end), Throws.InstanceOf<NMSException>());
        }

        A.CallTo(session).Where(call => call.Method.Name == (end == "CloseAsync" ? "CloseAsync" : "Close"))
            .MustHaveHappenedOnceExactly();
        Assert.That(() => context.Commit(), Throws.InstanceOf<IllegalStateException>());
        using INMSContext next = ccf.CreateContext(AcknowledgementMode.Transactional);
        next.CreateTextMessage();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional)).MustHaveHappenedTwiceExactly();
    }

    // With a cache, the producer would send in the session of whoever has it now.
    [Test]
    public async Task AProducerOfAClosedContextCannotBeUsed(
        [Values("Dispose", "Close", "CloseAsync")] string end, [Values] bool createdAsynchronously)
    {
        IQueue queue = A.Fake<IQueue>();
        IMessage message = A.Fake<IMessage>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageProducer target = A.Fake<IMessageProducer>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.CreateProducerAsync()).Returns(target);
        INMSContext context = new CachingConnectionFactory(connectionFactory).CreateContext();
        INMSProducer producer = createdAsynchronously ? await context.CreateProducerAsync() : context.CreateProducer();

        await End(context, end);

        Assert.That(() => producer.Send(queue, message), Throws.InstanceOf<IllegalStateException>());
        Assert.That(async () => await producer.SendAsync(queue, "text"), Throws.InstanceOf<IllegalStateException>());
        Assert.That(() => producer.CreateTextMessage(), Throws.InstanceOf<IllegalStateException>());
        A.CallTo(target).Where(call => call.Method.Name.StartsWith("Send", StringComparison.Ordinal)).MustNotHaveHappened();
    }

    // A SingleConnectionFactory can be derived from, to wrap or cache the sessions.
    [Test]
    public async Task ACallersOwnSessionWrapperIsClosedAndNotWhatItWraps(
        [Values("Dispose", "Close", "CloseAsync")] string end, [Values] bool withListener)
    {
        IQueue queue = A.Fake<IQueue>();
        IDecoratorSession wrapper = A.Fake<IDecoratorSession>();
        ISession target = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        A.CallTo(() => wrapper.TargetSession).Returns(target);
        A.CallTo(() => wrapper.CreateConsumer(queue)).Returns(consumer);
        INMSContext context = new WrappingConnectionFactory(A.Fake<IConnection>(), wrapper).CreateContext();
        INMSConsumer created = context.CreateConsumer(queue);
        if (withListener)
        {
            created.Listener += delegate { };
        }

        await End(context, end);

        A.CallTo(wrapper).Where(call => call.Method.Name == (end == "CloseAsync" ? "CloseAsync" : "Close"))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => consumer.Dispose()).MustHaveHappenedOnceExactly();
        A.CallTo(target).MustNotHaveHappened();
    }

    private class WrappingConnectionFactory : SingleConnectionFactory
    {
        private readonly ISession _wrapper;

        public WrappingConnectionFactory(IConnection connection, ISession wrapper) : base(connection)
        {
            _wrapper = wrapper;
        }

        public override Task<ISession> GetSessionAsync(IConnection con, AcknowledgementMode mode) => Task.FromResult(_wrapper);
    }

    private static async Task End(INMSContext context, string end)
    {
        switch (end)
        {
            case "Dispose": context.Dispose(); break;
            case "Close": context.Close(); break;
            default: await context.CloseAsync(); break;
        }
    }

    [Test]
    public void AConsumerThatWasDisposedIsNotDisposedAgainByItsContext()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.CreateConsumerAsync(queue, null, false)).Returns(consumer);
        INMSContext context = new CachingConnectionFactory(connectionFactory).CreateContext();
        context.CreateConsumer(queue).Dispose();

        context.Dispose();

        A.CallTo(() => consumer.Dispose()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AConsumerThatCannotBeDisposedDoesNotKeepTheSessionOpen()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        A.CallTo(() => session.CreateConsumerAsync(queue, null, false)).Returns(consumer);
        A.CallTo(() => consumer.Dispose()).Throws(new IllegalStateException("not here"));
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);
        INMSContext context = ccf.CreateContext();
        context.CreateConsumer(queue);

        Assert.That(() => context.Dispose(), Throws.Nothing);

        // The session is back in the cache.
        using INMSContext next = ccf.CreateContext();
        next.CreateTextMessage();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task ASecondCloseDoesNothing()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        context.CreateTextMessage();

        context.Dispose();
        context.Dispose();
        context.Close();
        await context.CloseAsync();

        A.CallTo(() => session.Close()).MustHaveHappenedOnceExactly();
        A.CallTo(() => session.CloseAsync()).MustNotHaveHappened();
    }

    [TestCaseSource(nameof(AsyncMethods))]
    public void AClosedContextCannotBeUsed(Func<INMSContext, Task> method)
    {
        IConnection connection = A.Fake<IConnection>();
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        context.Close();

        Assert.That(async () => await method(context), Throws.InstanceOf<IllegalStateException>());

        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustNotHaveHappened();
    }

    [Test]
    public void AClosedContextCannotBeUsedSynchronously()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnection connection = A.Fake<IConnection>();
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        context.Dispose();

        Assert.That(() => context.CreateConsumer(queue), Throws.InstanceOf<IllegalStateException>());
        Assert.That(() => context.CreateProducer(), Throws.InstanceOf<IllegalStateException>());
        Assert.That(() => context.Commit(), Throws.InstanceOf<IllegalStateException>());
        Assert.That(() => context.Transacted, Throws.InstanceOf<IllegalStateException>());
        Assert.That(() => context.ExceptionListener += delegate { }, Throws.InstanceOf<IllegalStateException>());

        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustNotHaveHappened();
    }

    // A send or receive does not go through the cached session, which after a commit would not know to roll back.
    [Test]
    public void WhatAContextDidAfterItsLastCommitIsRolledBack()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional)).Returns(session);
        A.CallTo(() => session.Transacted).Returns(true);
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);
        INMSContext context = ccf.CreateContext(AcknowledgementMode.Transactional);
        INMSConsumer consumer = context.CreateConsumer(queue);
        context.Commit();
        consumer.Receive();

        context.Dispose();

        A.CallTo(() => session.RollbackAsync()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ADisposedContextLeavesTheNextUserOfItsSessionAlone()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);
        INMSContext disposed = ccf.CreateContext();
        disposed.CreateTextMessage();
        disposed.Dispose();
        using INMSContext next = ccf.CreateContext();
        next.CreateTextMessage();

        Assert.That(() => disposed.Rollback(), Throws.InstanceOf<IllegalStateException>());

        A.CallTo(() => session.RollbackAsync()).MustNotHaveHappened();
    }

    [Test]
    public async Task ASessionThatOpensAfterItsContextWasDisposedIsClosed()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        TaskCompletionSource<ISession> opening = new TaskCompletionSource<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(opening.Task);
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        Task call = context.CreateMessageAsync();

        Task disposing = Task.Run(() => context.Dispose());
        disposing.Wait(TimeSpan.FromSeconds(1)); // it may wait for the session
        opening.SetResult(session);
        await disposing;
        try
        {
            await call;
        }
        catch (NMSException)
        {
            // The context is closed.
        }

        A.CallTo(() => session.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public async Task AConsumerCreatedWhileItsContextIsDisposedDoesNotStayOpen()
    {
        IQueue queue = A.Fake<IQueue>();
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        IMessageConsumer consumer = A.Fake<IMessageConsumer>();
        TaskCompletionSource<ISession> opening = new TaskCompletionSource<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(opening.Task);
        A.CallTo(() => session.CreateConsumerAsync(queue, null, false)).Returns(consumer);
        INMSContext context = new CachingConnectionFactory(connectionFactory).CreateContext();
        Task<INMSConsumer> creating = context.CreateConsumerAsync(queue);

        Task disposing = Task.Run(() => context.Dispose());
        disposing.Wait(TimeSpan.FromSeconds(1)); // it may wait for the consumer
        opening.SetResult(session);
        await disposing;
        try
        {
            await creating;
        }
        catch (NMSException)
        {
            // The context is closed.
        }

        A.CallTo(() => consumer.Dispose()).MustHaveHappenedOnceExactly();
    }

    // As from a message handler that the close of its session waits for.
    [Test]
    public void DisposingAContextAgainWhileItClosesItsSessionDoesNotHang()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        bool answered = false;
        A.CallTo(() => session.Close()).Invokes(() => answered = Task.Run(() => context.Dispose()).Wait(TimeSpan.FromSeconds(5)));
        context.CreateTextMessage();

        context.Dispose();

        Assert.That(answered, Is.True);
    }

    [Test]
    public async Task CreateProducerAsyncDoesNotBlockWhileTheProducerIsCreated()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        using INMSContext context = new SingleConnectionFactory(connection).CreateContext();

        await context.CreateProducerAsync();

        A.CallTo(() => session.CreateProducerAsync()).MustHaveHappenedOnceExactly();
        A.CallTo(() => session.CreateProducer()).MustNotHaveHappened();
    }

    [Test]
    public void AClosedContextTakesItsListenersOffTheConnection()
    {
        IConnection connection = A.Fake<IConnection>();
        INMSContext context = new SingleConnectionFactory(connection).CreateContext();
        ExceptionListener removed = _ => { };
        context.ExceptionListener += removed;
        context.ExceptionListener -= removed;
        context.ExceptionListener += delegate { };
        context.ConnectionInterruptedListener += delegate { };
        context.ConnectionResumedListener += delegate { };

        context.Dispose();
        context.ExceptionListener -= removed; // does not reach the connection, which others use

        A.CallTo(connection).Where(call => call.Method.Name == "remove_ExceptionListener").MustHaveHappenedTwiceExactly();
        A.CallTo(connection).Where(call => call.Method.Name == "remove_ConnectionInterruptedListener").MustHaveHappenedOnceExactly();
        A.CallTo(connection).Where(call => call.Method.Name == "remove_ConnectionResumedListener").MustHaveHappenedOnceExactly();
    }

    private static IEnumerable<TestCaseData> ConsumerMethods()
    {
        IQueue queue = A.Fake<IQueue>();
        ITopic topic = A.Fake<ITopic>();

        yield return Consumer("CreateConsumer", 1, c => c.CreateConsumer(queue));
        yield return Consumer("CreateConsumer", 2, c => c.CreateConsumer(queue, "selector"));
        yield return Consumer("CreateConsumer", 3, c => c.CreateConsumer(queue, "selector", true));
        yield return Consumer("CreateDurableConsumer", 2, c => c.CreateDurableConsumer(topic, "name"));
        yield return Consumer("CreateDurableConsumer", 3, c => c.CreateDurableConsumer(topic, "name", "selector"));
        yield return Consumer("CreateDurableConsumer", 4, c => c.CreateDurableConsumer(topic, "name", "selector", true));
        yield return Consumer("CreateSharedConsumer", 2, c => c.CreateSharedConsumer(topic, "name"));
        yield return Consumer("CreateSharedConsumer", 3, c => c.CreateSharedConsumer(topic, "name", "selector"));
        yield return Consumer("CreateSharedDurableConsumer", 2, c => c.CreateSharedDurableConsumer(topic, "name"));
        yield return Consumer("CreateSharedDurableConsumer", 3, c => c.CreateSharedDurableConsumer(topic, "name", "selector"));

        yield return AsyncConsumer("CreateConsumerAsync", 1, c => c.CreateConsumerAsync(queue));
        yield return AsyncConsumer("CreateConsumerAsync", 2, c => c.CreateConsumerAsync(queue, "selector"));
        yield return AsyncConsumer("CreateConsumerAsync", 3, c => c.CreateConsumerAsync(queue, "selector", true));
        yield return AsyncConsumer("CreateDurableConsumerAsync", 2, c => c.CreateDurableConsumerAsync(topic, "name"));
        yield return AsyncConsumer("CreateDurableConsumerAsync", 3, c => c.CreateDurableConsumerAsync(topic, "name", "selector"));
        yield return AsyncConsumer("CreateDurableConsumerAsync", 4, c => c.CreateDurableConsumerAsync(topic, "name", "selector", true));
        yield return AsyncConsumer("CreateSharedConsumerAsync", 2, c => c.CreateSharedConsumerAsync(topic, "name"));
        yield return AsyncConsumer("CreateSharedConsumerAsync", 3, c => c.CreateSharedConsumerAsync(topic, "name", "selector"));
        yield return AsyncConsumer("CreateSharedDurableConsumerAsync", 2, c => c.CreateSharedDurableConsumerAsync(topic, "name"));
        yield return AsyncConsumer("CreateSharedDurableConsumerAsync", 3, c => c.CreateSharedDurableConsumerAsync(topic, "name", "selector"));
    }

    private static TestCaseData Consumer(string sessionMethod, int arguments, Func<INMSContext, INMSConsumer> createConsumer)
    {
        return AsyncConsumer(sessionMethod, arguments, context => Task.FromResult(createConsumer(context)));
    }

    private static TestCaseData AsyncConsumer(string sessionMethod, int arguments, Func<INMSContext, Task<INMSConsumer>> createConsumer)
    {
        return new TestCaseData(sessionMethod, arguments, createConsumer).SetArgDisplayNames(sessionMethod, arguments.ToString());
    }

    private static IEnumerable<TestCaseData> AsyncMethods()
    {
        IQueue queue = A.Fake<IQueue>();

        foreach (TestCaseData consumer in ConsumerMethods())
        {
            string name = (string) consumer.Arguments[0];
            if (name.EndsWith("Async", StringComparison.Ordinal))
            {
                yield return Async($"{name}/{consumer.Arguments[1]}", (Func<INMSContext, Task>) consumer.Arguments[2]);
            }
        }

        yield return Async("CreateProducerAsync", c => c.CreateProducerAsync());
        yield return Async("UnsubscribeAsync", c => c.UnsubscribeAsync("name"));
        yield return Async("CreateBrowserAsync/1", c => c.CreateBrowserAsync(queue));
        yield return Async("CreateBrowserAsync/2", c => c.CreateBrowserAsync(queue, "selector"));
        yield return Async("GetQueueAsync", c => c.GetQueueAsync("name"));
        yield return Async("GetTopicAsync", c => c.GetTopicAsync("name"));
        yield return Async("CreateTemporaryQueueAsync", c => c.CreateTemporaryQueueAsync());
        yield return Async("CreateTemporaryTopicAsync", c => c.CreateTemporaryTopicAsync());
        yield return Async("CreateMessageAsync", c => c.CreateMessageAsync());
        yield return Async("CreateTextMessageAsync/0", c => c.CreateTextMessageAsync());
        yield return Async("CreateTextMessageAsync/1", c => c.CreateTextMessageAsync("text"));
        yield return Async("CreateMapMessageAsync", c => c.CreateMapMessageAsync());
        yield return Async("CreateObjectMessageAsync", c => c.CreateObjectMessageAsync("body"));
        yield return Async("CreateBytesMessageAsync/0", c => c.CreateBytesMessageAsync());
        yield return Async("CreateBytesMessageAsync/1", c => c.CreateBytesMessageAsync(new byte[1]));
        yield return Async("CreateStreamMessageAsync", c => c.CreateStreamMessageAsync());
        yield return Async("RecoverAsync", c => c.RecoverAsync());
        yield return Async("AcknowledgeAsync", c => c.AcknowledgeAsync());
        yield return Async("CommitAsync", c => c.CommitAsync());
        yield return Async("RollbackAsync", c => c.RollbackAsync());
    }

    private static TestCaseData Async(string displayName, Func<INMSContext, Task> method)
    {
        return new TestCaseData(method).SetArgDisplayNames(displayName);
    }

    [Test]
    public void DisposingAContextClosesItsSessionAndLeavesTheConnectionOpen()
    {
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        SingleConnectionFactory scf = new SingleConnectionFactory(connection);

        using (INMSContext context = scf.CreateContext())
        {
            context.CreateTextMessage(); // opens the session
        }

        A.CallTo(() => session.Close()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Dispose()).MustNotHaveHappened();
        A.CallTo(() => connection.Close()).MustNotHaveHappened();
    }

    [Test]
    public void DisposingAContextGivesItsSessionBackToTheCache()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession session = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).Returns(session);
        CachingConnectionFactory ccf = new CachingConnectionFactory(connectionFactory);

        for (int i = 0; i < 2; i++)
        {
            using (INMSContext context = ccf.CreateContext())
            {
                context.CreateTextMessage();
            }
        }

        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.AutoAcknowledge)).MustHaveHappenedOnceExactly();
        A.CallTo(() => session.CloseAsync()).MustNotHaveHappened();
        A.CallTo(() => connection.Dispose()).MustNotHaveHappened();
    }

    [Test]
    public void UsingConnection()
    {
        IConnection connection = A.Fake<IConnection>();

        SingleConnectionFactory scf = new SingleConnectionFactory(connection);
        INMSContext con1 = scf.CreateContext();
        con1.Start();
        con1.PurgeTempDestinations();
        con1.Stop(); // should be ignored
        con1.Close(); // should be ignored
        INMSContext con2 = scf.CreateContext();
        con2.Start();
        con1.PurgeTempDestinations();
        con2.Stop(); // should be ignored
        con2.Close(); // should be ignored.
        scf.Dispose();

        A.CallTo(() => connection.StartAsync()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.PurgeTempDestinations()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactory()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        INMSContext con1 = scf.CreateContext();
        con1.Start();
        con1.Close(); // should be ignored
        INMSContext con2 = scf.CreateContext();
        con2.Start();
        con2.Close(); //should be ignored
        scf.Dispose(); //should trigger actual close

        A.CallTo(() => connection.StartAsync()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactoryAndClientId()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ClientId = "MyId";
        INMSContext con1 = scf.CreateContext();
        con1.Start();
        con1.Close(); // should be ignored
        INMSContext con2 = scf.CreateContext();
        con2.Start();
        con2.Close(); // should be ignored
        scf.Dispose(); // should trigger actual close

        A.CallToSet(() => connection.ClientId).WhenArgumentsMatch(x => x.Get<string>(0) == "MyId").MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.StartAsync()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactoryAndReconnectOnException()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        TestConnection con = new TestConnection();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(con).Twice();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ReconnectOnException = true;
        INMSContext con1 = scf.CreateContext();

        con1.Start();
        con.FireExcpetionEvent(new NMSException(""));
        INMSContext con2 = scf.CreateContext();
        con2.Start();
        scf.Dispose();

        Assert.That(con.StartCount, Is.EqualTo(2));
        Assert.That(con.CloseCount, Is.EqualTo(2));
    }

    [Test]
    public void UsingConnectionFactoryAndExceptionListenerAndReconnectOnException()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        TestConnection con = new TestConnection();
        TestExceptionListener listener = new TestExceptionListener();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(con).Twice();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ExceptionListener = listener;
        scf.ReconnectOnException = true;
        INMSContext con1 = scf.CreateContext();
        //Assert.AreSame(listener, );
        con1.Start();
        con.FireExcpetionEvent(new NMSException(""));
        INMSContext con2 = scf.CreateContext();
        con2.Start();
        scf.Dispose();

        Assert.That(con.StartCount, Is.EqualTo(2));
        Assert.That(con.CloseCount, Is.EqualTo(2));
        Assert.That(listener.Count, Is.EqualTo(1));
    }
}
