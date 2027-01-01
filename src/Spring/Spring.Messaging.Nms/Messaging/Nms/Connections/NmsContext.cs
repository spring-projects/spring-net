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
using Microsoft.Extensions.Logging;
using Spring.Messaging.Nms.Support;

namespace Spring.Messaging.Nms.Connections;

internal class NmsContext : INMSContext
{
    private static readonly ILogger<NmsContext> Log = LogManager.GetLogger<NmsContext>();

    private readonly IConnection connection;
    private readonly AcknowledgementMode acknowledgementMode;
    private bool autoStart = true;
    private ISession session;

    // Held while the session or a consumer is created, so that a close waits for it and nothing is created after.
    private readonly SemaphoreSlimLock lockRoot = new SemaphoreSlimLock();

    // How far the context is closed, guarded by ownLock. A close can fail, and the next one then tries again.
    private bool closing; // nothing new is made
    private bool closeUnderWay; // a call is closing the session
    private bool sessionEnded; // the session is not given out any more, also if it is still to be closed

    // What the context gives back when it is closed, guarded by ownLock. The connection is shared and outlives it.
    private readonly object ownLock = new object();
    private readonly HashSet<NmsConsumer> consumers = new HashSet<NmsConsumer>();
    private ExceptionListener exceptionListeners;
    private ConnectionInterruptedListener interruptedListeners;
    private ConnectionResumedListener resumedListeners;

    public NmsContext(IConnection connection, AcknowledgementMode acknowledgementMode)
    {
        this.connection = connection;
        this.acknowledgementMode = acknowledgementMode;
    }

    public void Dispose()
    {
        try
        {
            Close();
        }
        catch (Exception ex)
        {
            Log.LogDebug(ex, "Could not close NMS context");
        }
    }

    public void Start()
    {
        StartAsync().GetAsyncResult();
    }

    public Task StartAsync()
    {
        return connection.StartAsync();
    }

    public bool IsStarted => connection.IsStarted;

    public void Stop()
    {
        StopAsync().GetAsyncResult();
    }

    public Task StopAsync()
    {
        return connection.StopAsync();
    }

    public INMSContext CreateContext(AcknowledgementMode ackMode)
    {
        return new NmsContext(connection, ackMode);
    }

    public INMSProducer CreateProducer()
    {
        ISession current = GetSession();
        return new NmsProducer(current, current.CreateProducer(), ThrowIfSessionEnded);
    }

    public async Task<INMSProducer> CreateProducerAsync()
    {
        ISession current = await GetSessionAsync().Awaiter();
        return new NmsProducer(current, await current.CreateProducerAsync().Awaiter(), ThrowIfSessionEnded);
    }

    public INMSConsumer CreateConsumer(IDestination destination)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateConsumer(destination)));
    }

    public INMSConsumer CreateConsumer(IDestination destination, string selector)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateConsumer(destination, selector)));
    }

    public INMSConsumer CreateConsumer(IDestination destination, string selector, bool noLocal)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateConsumer(destination, selector, noLocal)));
    }

    public INMSConsumer CreateDurableConsumer(ITopic destination, string subscriptionName)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateDurableConsumer(destination, subscriptionName)));
    }

    public INMSConsumer CreateDurableConsumer(ITopic destination, string subscriptionName, string selector)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateDurableConsumer(destination, subscriptionName, selector)));
    }

    public INMSConsumer CreateDurableConsumer(ITopic destination, string subscriptionName, string selector, bool noLocal)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateDurableConsumer(destination, subscriptionName, selector, noLocal)));
    }

    public INMSConsumer CreateSharedConsumer(ITopic destination, string subscriptionName)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateSharedConsumer(destination, subscriptionName)));
    }

    public INMSConsumer CreateSharedConsumer(ITopic destination, string subscriptionName, string selector)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateSharedConsumer(destination, subscriptionName, selector)));
    }

    public INMSConsumer CreateSharedDurableConsumer(ITopic destination, string subscriptionName)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateSharedDurableConsumer(destination, subscriptionName)));
    }

    public INMSConsumer CreateSharedDurableConsumer(ITopic destination, string subscriptionName, string selector)
    {
        return PrepareConsumer(NewConsumer(s => s.CreateSharedDurableConsumer(destination, subscriptionName, selector)));
    }

    public Task<INMSConsumer> CreateConsumerAsync(IDestination destination)
    {
        return NewConsumerAsync(s => s.CreateConsumerAsync(destination));
    }

    public Task<INMSConsumer> CreateConsumerAsync(IDestination destination, string selector)
    {
        return NewConsumerAsync(s => s.CreateConsumerAsync(destination, selector));
    }

    public Task<INMSConsumer> CreateConsumerAsync(IDestination destination, string selector, bool noLocal)
    {
        return NewConsumerAsync(s => s.CreateConsumerAsync(destination, selector, noLocal));
    }

    public Task<INMSConsumer> CreateDurableConsumerAsync(ITopic destination, string subscriptionName)
    {
        return NewConsumerAsync(s => s.CreateDurableConsumerAsync(destination, subscriptionName));
    }

    public Task<INMSConsumer> CreateDurableConsumerAsync(ITopic destination, string subscriptionName, string selector)
    {
        return NewConsumerAsync(s => s.CreateDurableConsumerAsync(destination, subscriptionName, selector));
    }

    public Task<INMSConsumer> CreateDurableConsumerAsync(ITopic destination, string subscriptionName, string selector, bool noLocal)
    {
        return NewConsumerAsync(s => s.CreateDurableConsumerAsync(destination, subscriptionName, selector, noLocal));
    }

    public Task<INMSConsumer> CreateSharedConsumerAsync(ITopic destination, string subscriptionName)
    {
        return NewConsumerAsync(s => s.CreateSharedConsumerAsync(destination, subscriptionName));
    }

    public Task<INMSConsumer> CreateSharedConsumerAsync(ITopic destination, string subscriptionName, string selector)
    {
        return NewConsumerAsync(s => s.CreateSharedConsumerAsync(destination, subscriptionName, selector));
    }

    public Task<INMSConsumer> CreateSharedDurableConsumerAsync(ITopic destination, string subscriptionName)
    {
        return NewConsumerAsync(s => s.CreateSharedDurableConsumerAsync(destination, subscriptionName));
    }

    public Task<INMSConsumer> CreateSharedDurableConsumerAsync(ITopic destination, string subscriptionName, string selector)
    {
        return NewConsumerAsync(s => s.CreateSharedDurableConsumerAsync(destination, subscriptionName, selector));
    }

    public void Unsubscribe(string name)
    {
        UnsubscribeAsync(name).GetAsyncResult();
    }

    public Task UnsubscribeAsync(string name)
    {
        return WithSessionAsync(s => s.UnsubscribeAsync(name));
    }

    public IQueueBrowser CreateBrowser(IQueue queue)
    {
        return CreateBrowserAsync(queue).GetAsyncResult();
    }

    public Task<IQueueBrowser> CreateBrowserAsync(IQueue queue)
    {
        return WithSessionAsync(s => s.CreateBrowserAsync(queue));
    }

    public IQueueBrowser CreateBrowser(IQueue queue, string selector)
    {
        return CreateBrowserAsync(queue, selector).GetAsyncResult();
    }

    public Task<IQueueBrowser> CreateBrowserAsync(IQueue queue, string selector)
    {
        return WithSessionAsync(s => s.CreateBrowserAsync(queue, selector));
    }

    public IQueue GetQueue(string name)
    {
        return GetQueueAsync(name).GetAsyncResult();
    }

    public Task<IQueue> GetQueueAsync(string name)
    {
        return WithSessionAsync(s => s.GetQueueAsync(name));
    }

    public ITopic GetTopic(string name)
    {
        return GetTopicAsync(name).GetAsyncResult();
    }

    public Task<ITopic> GetTopicAsync(string name)
    {
        return WithSessionAsync(s => s.GetTopicAsync(name));
    }

    public ITemporaryQueue CreateTemporaryQueue()
    {
        return CreateTemporaryQueueAsync().GetAsyncResult();
    }

    public Task<ITemporaryQueue> CreateTemporaryQueueAsync()
    {
        return WithSessionAsync(s => s.CreateTemporaryQueueAsync());
    }

    public ITemporaryTopic CreateTemporaryTopic()
    {
        return CreateTemporaryTopicAsync().GetAsyncResult();
    }

    public Task<ITemporaryTopic> CreateTemporaryTopicAsync()
    {
        return WithSessionAsync(s => s.CreateTemporaryTopicAsync());
    }

    public IMessage CreateMessage()
    {
        return CreateMessageAsync().GetAsyncResult();
    }

    public Task<IMessage> CreateMessageAsync()
    {
        return WithSessionAsync(s => s.CreateMessageAsync());
    }

    public ITextMessage CreateTextMessage()
    {
        return CreateTextMessageAsync().GetAsyncResult();
    }

    public Task<ITextMessage> CreateTextMessageAsync()
    {
        return WithSessionAsync(s => s.CreateTextMessageAsync());
    }

    public ITextMessage CreateTextMessage(string text)
    {
        return CreateTextMessageAsync(text).GetAsyncResult();
    }

    public Task<ITextMessage> CreateTextMessageAsync(string text)
    {
        return WithSessionAsync(s => s.CreateTextMessageAsync(text));
    }

    public IMapMessage CreateMapMessage()
    {
        return CreateMapMessageAsync().GetAsyncResult();
    }

    public Task<IMapMessage> CreateMapMessageAsync()
    {
        return WithSessionAsync(s => s.CreateMapMessageAsync());
    }

    public IObjectMessage CreateObjectMessage(object body)
    {
        return CreateObjectMessageAsync(body).GetAsyncResult();
    }

    public Task<IObjectMessage> CreateObjectMessageAsync(object body)
    {
        return WithSessionAsync(s => s.CreateObjectMessageAsync(body));
    }

    public IBytesMessage CreateBytesMessage()
    {
        return CreateBytesMessageAsync().GetAsyncResult();
    }

    public Task<IBytesMessage> CreateBytesMessageAsync()
    {
        return WithSessionAsync(s => s.CreateBytesMessageAsync());
    }

    public IBytesMessage CreateBytesMessage(byte[] body)
    {
        return CreateBytesMessageAsync(body).GetAsyncResult();
    }

    public Task<IBytesMessage> CreateBytesMessageAsync(byte[] body)
    {
        return WithSessionAsync(s => s.CreateBytesMessageAsync(body));
    }

    public IStreamMessage CreateStreamMessage()
    {
        return CreateStreamMessageAsync().GetAsyncResult();
    }

    public Task<IStreamMessage> CreateStreamMessageAsync()
    {
        return WithSessionAsync(s => s.CreateStreamMessageAsync());
    }

    public void Close()
    {
        // Only what this context made is its own: it shares the connection, which the factory closes.
        NmsConsumer[] open;
        ISession ending;
        using (lockRoot.Lock())
        {
            (open, ending) = BeginClose();
        }

        if (ending == null)
        {
            return;
        }

        try
        {
            ending = PrepareClose(open, ending);
            try
            {
                ConnectionCloseGate.Close(ending);
                SessionClosed();
            }
            catch when (ending is IDecoratorSession)
            {
                // It couldn't go back to its cache, so what it wraps is closed.
                ConnectionCloseGate.Close(KeepTarget(ending));
                SessionClosed();
                throw;
            }
        }
        finally
        {
            EndCloseAttempt();
        }
    }

    public async Task CloseAsync()
    {
        NmsConsumer[] open;
        ISession ending;
        using (await lockRoot.LockAsync().Awaiter())
        {
            (open, ending) = BeginClose();
        }

        if (ending == null)
        {
            return;
        }

        try
        {
            ending = PrepareClose(open, ending);
            try
            {
                await ConnectionCloseGate.CloseAsync(ending).Awaiter();
                SessionClosed();
            }
            catch when (ending is IDecoratorSession)
            {
                // It couldn't go back to its cache, so what it wraps is closed.
                await ConnectionCloseGate.CloseAsync(KeepTarget(ending)).Awaiter();
                SessionClosed();
                throw;
            }
        }
        finally
        {
            EndCloseAttempt();
        }
    }

    public void Recover()
    {
        RecoverAsync().GetAsyncResult();
    }

    public Task RecoverAsync()
    {
        return WithSessionAsync(s => s.RecoverAsync());
    }

    public void Acknowledge()
    {
        AcknowledgeAsync().GetAsyncResult();
    }

    public Task AcknowledgeAsync()
    {
        return WithSessionAsync(s => s.AcknowledgeAsync());
    }

    public void Commit()
    {
        CommitAsync().GetAsyncResult();
    }

    public Task CommitAsync()
    {
        return WithSessionAsync(s => s.CommitAsync());
    }

    public void Rollback()
    {
        RollbackAsync().GetAsyncResult();
    }

    public Task RollbackAsync()
    {
        return WithSessionAsync(s => s.RollbackAsync());
    }

    public void PurgeTempDestinations()
    {
        connection.PurgeTempDestinations();
    }

    public ConsumerTransformerDelegate ConsumerTransformer
    {
        get => GetSession().ConsumerTransformer;
        set => GetSession().ConsumerTransformer = value;
    }

    public ProducerTransformerDelegate ProducerTransformer
    {
        get => GetSession().ProducerTransformer;
        set => GetSession().ProducerTransformer = value;
    }

    public TimeSpan RequestTimeout
    {
        get => GetSession().RequestTimeout;
        set => GetSession().RequestTimeout = value;
    }

    public bool Transacted => GetSession().Transacted;

    public AcknowledgementMode AcknowledgementMode => acknowledgementMode;

    public string ClientId
    {
        get => connection.ClientId;
        set => connection.ClientId = value;
    }

    public bool AutoStart
    {
        get => autoStart;
        set => autoStart = value;
    }

    public event SessionTxEventDelegate TransactionStartedListener
    {
        add => GetSession().TransactionStartedListener += value;
        remove => GetSession().TransactionStartedListener -= value;
    }

    public event SessionTxEventDelegate TransactionCommittedListener
    {
        add => GetSession().TransactionCommittedListener += value;
        remove => GetSession().TransactionCommittedListener -= value;
    }

    public event SessionTxEventDelegate TransactionRolledBackListener
    {
        add => GetSession().TransactionRolledBackListener += value;
        remove => GetSession().TransactionRolledBackListener -= value;
    }

    public event ExceptionListener ExceptionListener
    {
        add
        {
            lock (ownLock)
            {
                ThrowIfClosing();
                connection.ExceptionListener += value;
                exceptionListeners += value;
            }
        }
        remove
        {
            lock (ownLock)
            {
                // Once closing, the handlers are off, and another user of the connection may have added the same one.
                if (!closing)
                {
                    connection.ExceptionListener -= value;
                    exceptionListeners -= value;
                }
            }
        }
    }

    public event ConnectionInterruptedListener ConnectionInterruptedListener
    {
        add
        {
            lock (ownLock)
            {
                ThrowIfClosing();
                connection.ConnectionInterruptedListener += value;
                interruptedListeners += value;
            }
        }
        remove
        {
            lock (ownLock)
            {
                // Once closing, the handlers are off, and another user of the connection may have added the same one.
                if (!closing)
                {
                    connection.ConnectionInterruptedListener -= value;
                    interruptedListeners -= value;
                }
            }
        }
    }

    public event ConnectionResumedListener ConnectionResumedListener
    {
        add
        {
            lock (ownLock)
            {
                ThrowIfClosing();
                connection.ConnectionResumedListener += value;
                resumedListeners += value;
            }
        }
        remove
        {
            lock (ownLock)
            {
                // Once closing, the handlers are off, and another user of the connection may have added the same one.
                if (!closing)
                {
                    connection.ConnectionResumedListener -= value;
                    resumedListeners -= value;
                }
            }
        }
    }

    private INMSConsumer PrepareConsumer(INMSConsumer consumer)
    {
        return PrepareConsumerAsync(consumer).GetAsyncResult();
    }

    private async Task<INMSConsumer> PrepareConsumerAsync(INMSConsumer consumer)
    {
        if (autoStart)
        {
            await connection.StartAsync().Awaiter();
        }

        return consumer;
    }

    private NmsConsumer NewConsumer(Func<ISession, IMessageConsumer> create)
    {
        using (lockRoot.Lock())
        {
            ThrowIfClosing();
            return Track(create(OpenSessionAsync().GetAsyncResult()));
        }
    }

    private async Task<INMSConsumer> NewConsumerAsync(Func<ISession, Task<IMessageConsumer>> create)
    {
        NmsConsumer consumer;
        using (await lockRoot.LockAsync().Awaiter())
        {
            ThrowIfClosing();
            ISession current = await OpenSessionAsync().Awaiter();
            consumer = Track(await create(current).Awaiter());
        }

        return await PrepareConsumerAsync(consumer).Awaiter();
    }

    private NmsConsumer Track(IMessageConsumer target)
    {
        NmsConsumer consumer = new NmsConsumer(target, Forget);
        lock (ownLock)
        {
            consumers.Add(consumer);
        }

        return consumer;
    }

    private void Forget(NmsConsumer consumer)
    {
        lock (ownLock)
        {
            consumers.Remove(consumer);
        }
    }

    // The caller holds lockRoot. From here on the context makes nothing new. Returns what this call has to close:
    // nothing if there is no session left, or if another call is at it.
    private (NmsConsumer[] Consumers, ISession Session) BeginClose()
    {
        lock (ownLock)
        {
            if (!closing)
            {
                closing = true;

                // One at a time: a combined delegate is only removed where the connection has it in one piece.
                foreach (ExceptionListener listener in Each(exceptionListeners))
                {
                    connection.ExceptionListener -= listener;
                }

                foreach (ConnectionInterruptedListener listener in Each(interruptedListeners))
                {
                    connection.ConnectionInterruptedListener -= listener;
                }

                foreach (ConnectionResumedListener listener in Each(resumedListeners))
                {
                    connection.ConnectionResumedListener -= listener;
                }
            }

            if (closeUnderWay || session == null)
            {
                return (Array.Empty<NmsConsumer>(), null);
            }

            closeUnderWay = true;
            NmsConsumer[] open = consumers.ToArray();
            consumers.Clear();
            return (open, session);
        }
    }

    private void SessionClosed()
    {
        lock (ownLock)
        {
            session = null;
        }
    }

    private void EndCloseAttempt()
    {
        lock (ownLock)
        {
            closeUnderWay = false;
        }
    }

    // Keeps the session that the given one wraps, as what is left to close.
    private ISession KeepTarget(ISession wrapper)
    {
        ISession target = ConnectionFactoryUtils.GetTargetSession(wrapper);
        lock (ownLock)
        {
            sessionEnded = true;
            return session = target;
        }
    }

    private static IEnumerable<Delegate> Each(Delegate combined)
    {
        return combined?.GetInvocationList() ?? Array.Empty<Delegate>();
    }

    // Returns what to close for the given session. Outside the locks: a message handler that the close of a consumer
    // or of the session waits for may use the context.
    private ISession PrepareClose(NmsConsumer[] open, ISession ending)
    {
        // ActiveMQ acknowledges a message when its consumer is closed just before the listener gets it, while closing the
        // session lets it finish that message first. So a cached session with a listener does not go back to its cache.
        if (ending is CachedSession && open.Any(consumer => consumer.HasListener))
        {
            ISession target = ConnectionFactoryUtils.GetTargetSession(ending);
            lock (ownLock)
            {
                return session = target;
            }
        }

        // A wrapper, such as a cached session, keeps the consumers that are not disposed, and can give its session to
        // another caller once it is closed.
        if (ending is IDecoratorSession)
        {
            lock (ownLock)
            {
                sessionEnded = true;
            }

            DisposeConsumers(open);
        }

        // Closing any other session closes its consumers.
        return ending;
    }

    private static void DisposeConsumers(NmsConsumer[] open)
    {
        foreach (NmsConsumer consumer in open)
        {
            try
            {
                consumer.Dispose();
            }
            catch (Exception ex)
            {
                Log.LogDebug(ex, "Could not close NMS consumer");
            }
        }
    }

    private void ThrowIfClosing()
    {
        lock (ownLock)
        {
            if (closing)
            {
                throw new IllegalStateException("The NMSContext is closed.");
            }
        }
    }

    // While a session closes, the handlers that it waits for can still use it, unless it goes back to a cache.
    private void ThrowIfSessionEnded()
    {
        lock (ownLock)
        {
            if (sessionEnded || (closing && session == null))
            {
                throw new IllegalStateException("The NMSContext is closed.");
            }
        }
    }

    // For the methods that return a task: they don't block while the session is opened.
    private async Task<T> WithSessionAsync<T>(Func<ISession, Task<T>> action)
    {
        ISession current = await GetSessionAsync().Awaiter();
        return await action(current).Awaiter();
    }

    private async Task WithSessionAsync(Func<ISession, Task> action)
    {
        ISession current = await GetSessionAsync().Awaiter();
        await action(current).Awaiter();
    }

    private ISession GetSession()
    {
        return GetSessionAsync().GetAsyncResult();
    }

    private async Task<ISession> GetSessionAsync()
    {
        using (await lockRoot.LockAsync().Awaiter())
        {
            return await OpenSessionAsync().Awaiter();
        }
    }

    // The caller holds lockRoot.
    private async Task<ISession> OpenSessionAsync()
    {
        lock (ownLock)
        {
            ThrowIfSessionEnded();
            if (session != null)
            {
                return session;
            }
        }

        return session = await connection.CreateSessionAsync(acknowledgementMode).Awaiter();
    }
}
