/*
 * Copyright 2002-2010 the original author or authors.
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

using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;
using Spring.Messaging.Nms.Support;
using Apache.NMS;
using Microsoft.Extensions.Logging;
using Spring.Transaction.Support;
using Spring.Util;

namespace Spring.Messaging.Nms.Listener;

/// <summary>
/// Message listener container that uses the plain NMS client API's
/// MessageConsumer.Listener method to create concurrent
/// MessageConsumers for the specified listeners.
/// </summary>
/// <remarks>
/// <para>
/// The container has sessions and consumers only while it runs. <see cref="AbstractListenerContainer.Stop"/> closes them,
/// so that the messages stay in the queue, or in the durable subscription, until the next
/// <see cref="AbstractListenerContainer.Start"/>. This matters with a connection that others share, such as the one of a
/// <see cref="SingleConnectionFactory"/>: that one keeps running, and would go on delivering messages. A listener that is
/// processing a message at that time finishes, and its message is acknowledged as usual. <c>Stop()</c> waits for it,
/// unless a listener of this container makes the call.
/// </para>
/// <para>
/// A topic without a durable subscription is different, because there the consumer is the subscription. If the connection
/// belongs to this container alone, the consumer stays, and gets what was sent in the meantime after the next start.
/// With a shared connection it is closed, and misses it.
/// </para>
/// </remarks>
/// <author>Mark Pollack</author>
public class SimpleMessageListenerContainer : AbstractMessageListenerContainer, IExceptionListener
{
    private readonly ILogger<SimpleMessageListenerContainer> logger = LogManager.GetLogger<SimpleMessageListenerContainer>();

    /// <summary>
    /// The default recovery time interval between connection reconnection attempts
    /// </summary>
    public static string DEFAULT_RECOVERY_INTERVAL = "5s";

    /// <summary>
    /// The total time connection recovery will be attempted.
    /// </summary>
    public static string DEFAULT_MAX_RECOVERY_TIME = "10m";

    private bool pubSubNoLocal = false;

    private int concurrentConsumers = 1;

    // The states, and who moves between them:
    // - Started, stopped or shut down: Start(), Stop() and Shutdown(), on any thread, also that of a listener.
    // - The shared connection, sound or failed: OnException() marks it failed. While the container runs, a recovery thread
    //   replaces it, one at a time; while it is stopped, the next Start() does. No sessions are created meanwhile, and a
    //   connection of its own is closed only after the sessions, because closing it closes them without waiting.
    // - A session, live or closing: a closing one has a thread of its own that closes it, or waits for its listener to
    //   return (deferred), which Start() can take back. Only OnSessionClosed() removes it.
    // - A listener's call changes the state and returns. What can wait for the connection, or for that listener, is done
    //   on a thread of its own, which goes by the state it finds, or by whoever closes the last session.
    // Nothing waits for a listener while it holds consumersMonitor. Stopping or closing a connection can wait for the
    // listeners under sharedConnectionMonitor, so a listener's calls must not need that one.

    // One for each session with its consumer; null while there are none.
    private List<SimpleMessageListener> listeners;

    // Those that are no longer used, until their sessions are closed.
    private readonly List<SimpleMessageListener> closing = new List<SimpleMessageListener>();

    // What is left to do when sessions have been closed.
    private bool stopConnectionWhenClosed;
    private bool releaseConnectionWhenClosed;

    // The provider has reported a failure, and no new connection has been made since.
    private volatile bool connectionFailed;

    // A Start() has made that new connection, so a recovery that is still under way must leave it alone.
    private bool replacedByStart;

    // A recovery has discarded the sessions and not yet replaced the connection, so no new ones belong on it.
    private volatile bool replacingConnection;

    // The number of Start() calls that are doing the same. Several can, and beside a recovery.
    private int startsReplacing;

    // The recovery for the last failure has stopped trying, so a Start() replaces the connection itself.
    private volatile bool recoveryGivenUp;

    private readonly object recoveryMonitor = new object();

    // Guards the fields above. Nothing that waits for a listener may happen while it is held.
    private object consumersMonitor = new object();

    private TimeSpan recoveryInterval = new TimeSpan(0, 0, 0, 5, 0);

    private TimeSpan maxRecoveryTime = new TimeSpan(0, 0, 10, 0, 0);

    /// <summary>
    /// Gets or sets a value indicating whether to inhibit the delivery of messages published by its own connection.
    /// Default is "false".
    /// </summary>
    /// <value><c>true</c> if should inhibit the delivery of messages published by its own connection; otherwise, <c>false</c>.</value>
    public bool PubSubNoLocal
    {
        get { return pubSubNoLocal; }
        set { pubSubNoLocal = value; }
    }

    /// <summary>
    /// Specify the number of concurrent consumers to create. Default is 1.
    /// </summary>
    /// <remarks>
    /// Raising the number of concurrent consumers is recommendable in order
    /// to scale the consumption of messages coming in from a queue. However,
    /// note that any ordering guarantees are lost once multiple consumers are
    /// registered. In general, stick with 1 consumer for low-volume queues.
    /// <para>Do not raise the number of concurrent consumers for a topic.
    /// This would lead to concurrent consumption of the same message,
    /// which is hardly ever desirable.
    /// </para>
    /// </remarks>
    /// <value>The concurrent consumers.</value>
    public int ConcurrentConsumers
    {
        set
        {
            AssertUtils.IsTrue(value > 0, "'ConcurrentConsumer' value must be at least 1 (one)");
            concurrentConsumers = value;
        }
    }

    /// <summary>
    /// Sets the time interval between connection recovery attempts.  The default is 5 seconds.
    /// </summary>
    /// <value>The recovery interval.</value>
    public TimeSpan RecoveryInterval
    {
        set { recoveryInterval = value; }
    }

    /// <summary>
    /// Sets the max recovery time to try reconnection attempts.  The default is 10 minutes.
    /// </summary>
    /// <value>The max recovery time.</value>
    public TimeSpan MaxRecoveryTime
    {
        set { maxRecoveryTime = value; }
    }

    /// <summary>
    /// Always use a shared NMS connection
    /// </summary>
    protected override bool SharedConnectionEnabled
    {
        get { return true; }
    }

    /// <summary>
    /// Call base class for valdation and then check that if the subscription is durable that the number of
    /// concurrent consumers is equal to one.
    /// </summary>
    protected override void ValidateConfiguration()
    {
        base.ValidateConfiguration();
        if (SubscriptionDurable && concurrentConsumers != 1)
        {
            throw new ArgumentException("Only 1 concurrent consumer supported for durable subscription");
        }
    }

    /// <summary>
    /// Always process a message that has reached a consumer, also while this container stops. The provider can
    /// acknowledge it whatever the listener does, so that a rejected message would be lost.
    /// </summary>
    internal override bool AcceptsDeliveredMessages => AcceptMessagesWhileStopping || RunningAllowed;

    /// <summary>
    /// Creates the specified number of concurrent consumers,
    /// in the form of a JMS Session plus associated MessageConsumer,
    /// unless this container waits for its first start.
    /// </summary>
    /// <see cref="CreateListenerConsumer"/>
    protected override void DoInitialize()
    {
        EstablishSharedConnection();
        InitializeConsumers();
    }

    /// <summary>
    /// Re-initializes this container's NMS message consumers,
    /// if not initialized already.
    /// </summary>
    /// <remarks>
    /// When a listener of this container makes the call, it returns at once: the connection and the consumers are
    /// started on another thread, and an error there is handled like one of the connection, by <see cref="OnException"/>.
    /// </remarks>
    protected override void DoStart()
    {
        if (SimpleMessageListener.IsCurrentFlowOf(this))
        {
            StartFromListener();
            return;
        }

        // This starts a container again that has been shut down, but not one that is being shut down now.
        if (!TryTakeBackShutdown())
        {
            return;
        }

        // A Shutdown() that a listener called can have left the release of the connection to its last session.
        lock (consumersMonitor)
        {
            releaseConnectionWhenClosed = false;
        }

        bool connected;
        try
        {
            // A container that runs has a recovery of its own for a failed connection, unless that has given up.
            connected = IsStarted && !recoveryGivenUp
                ? StartUnlessShutDown(() => base.DoStart())
                : StartOnSoundConnection(() => base.DoStart());
        }
        catch (Exception)
        {
            // Sessions of a connection that could not be started are of no use, and would keep the next Start() from
            // creating new ones.
            DiscardSessions();
            throw;
        }

        if (connected)
        {
            InitializeConsumers();
        }
    }

    // Whatever closes or stops the connection can be waiting for the listener that calls, so this takes no lock of it.
    private void StartFromListener()
    {
        bool wasStopped;
        lock (consumersMonitor)
        {
            lock (lifecycleMonitor)
            {
                // The shutdown that is under way would have to close what this creates.
                if (IsShutDown)
                {
                    return;
                }

                wasStopped = !IsStarted;
                MarkStarted();
            }

            // A session that its listener has asked to close, and that is still open, is used again. This can't wait:
            // the listener is about to return, and its session would be closed.
            if (listeners == null)
            {
                List<SimpleMessageListener> kept = closing.FindAll(listener => listener.TryKeep());
                if (kept.Count > 0)
                {
                    closing.RemoveAll(kept.Contains);
                    listeners = kept;
                }
            }

            // A Stop() that waits for sessions to close gives up, now that the container is started again.
            Monitor.PulseAll(consumersMonitor);
        }

        SimpleMessageListener.StartDetached(() => FinishListenerCall(wasStopped), "NMS listener container start");
    }

    // What a listener's Start() or Stop() has left to do. The container may have been started, stopped or shut down
    // since, so this goes by what it is now. On a thread of its own: no exception may leave it.
    private void FinishListenerCall(bool replaceFailedConnection)
    {
        try
        {
            if (IsShutDown)
            {
                return;
            }

            if (!IsStarted)
            {
                if (PubSubDomain && !SubscriptionDurable)
                {
                    StopTopicSubscription();
                }

                return;
            }

            bool connected = replaceFailedConnection || recoveryGivenUp
                ? StartOnSoundConnection(Connect)
                : StartUnlessShutDown(Connect);
            if (!connected || FactoryDisposed)
            {
                return;
            }

            // A Stop() can have come in between.
            if (!IsStarted)
            {
                // The sessions go first: see StopSharedConnectionOnShutdown().
                if (!PubSubDomain || SubscriptionDurable)
                {
                    CloseSessions(onlyIfStopped: true);
                }

                StopIdleSharedConnection();
                return;
            }

            InitializeConsumers();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not finish what a listener's Start() or Stop() of its container had left to do");

            // There is no caller to try again, so the recovery does.
            if (IsStarted)
            {
                OnException(ex);
            }
        }

        void Connect()
        {
            // Nobody outside the container waits for this thread: like the recovery, it leaves a disposed factory alone.
            if (!FactoryDisposed)
            {
                EstablishSharedConnection();
                StartSharedConnection();
            }
        }
    }

    // For a Start() of a container that is stopped, or whose recovery has given up: replaces the connection if it has
    // failed. Returns false if a Shutdown() came first. Asks under the lock, because a recovery that is trying to connect
    // takes the mark away until it has failed.
    private bool StartOnSoundConnection(Action start)
    {
        bool failed = false;
        bool connected = StartUnlessShutDown(() =>
        {
            failed = connectionFailed;
            if (!failed)
            {
                start();
            }
        });
        return connected && failed ? StartOnNewConnection(start) : connected;
    }

    // Replaces the failed connection for such a Start(), and starts the new one. Returns false, with nothing created, if
    // a Shutdown() came first. No consumers are created meanwhile: the caller does that afterwards.
    private bool StartOnNewConnection(Action start)
    {
        Interlocked.Increment(ref startsReplacing);
        try
        {
            // A subscription to a topic can have stayed open, and the recovery may not have come to it yet.
            DiscardSessions();
            WaitForSessionsOfOwnConnection();
            return StartUnlessShutDown(() =>
            {
                if (connectionFailed)
                {
                    connectionFailed = false;
                    replacedByStart = true;
                    DiscardSharedConnection();
                    replacingConnection = false;
                }

                try
                {
                    start();
                }
                catch (Exception)
                {
                    // A recovery that waits for its next attempt must not take this for a new connection.
                    connectionFailed = true;
                    replacedByStart = false;
                    throw;
                }
            });
        }
        finally
        {
            Interlocked.Decrement(ref startsReplacing);
        }
    }

    // Runs start, which connects, under the lock of the connection. Returns false if a Shutdown() came first: the caller
    // then creates nothing.
    private bool StartUnlessShutDown(Action start)
    {
        lock (sharedConnectionMonitor)
        {
            // A Shutdown() makes itself known before it releases the connection under this lock.
            if (IsShutDown)
            {
                return false;
            }

            start();

            // It can have come while start() connected, and start() may have noted that the container runs.
            if (IsShutDown)
            {
                MarkStopped();
                return false;
            }
        }

        return true;
    }

    // No sessions belong on the connection that there is.
    private bool ReplacingConnection => replacingConnection || Volatile.Read(ref startsReplacing) > 0;

    // Closing a connection closes its sessions too, and doesn't wait for one that is being closed already: the listener
    // at work on it would lose its session before its message is acknowledged. A shared connection isn't closed here.
    private void WaitForSessionsOfOwnConnection()
    {
        if (ConnectionFactory is SingleConnectionFactory)
        {
            return;
        }

        lock (consumersMonitor)
        {
            while (closing.Count > 0)
            {
                Monitor.Wait(consumersMonitor);
            }
        }
    }

    /// <summary>
    /// Closes the sessions with their consumers, and stops the shared connection. Returns when the listeners have finished
    /// the messages they are processing, except when a listener of this container makes the call.
    /// </summary>
    protected override void DoStop()
    {
        MarkStopped();
        bool fromListener = SimpleMessageListener.IsCurrentFlowOf(this);
        if (PubSubDomain && !SubscriptionDurable)
        {
            // Stopping the connection waits for the listeners, also for the one that makes this call.
            if (fromListener)
            {
                SimpleMessageListener.StartDetached(() => FinishListenerCall(false), "NMS listener container stop");
            }
            else
            {
                StopTopicSubscription();
            }

            return;
        }

        // The sessions go first. Stopping the connection waits for the listeners, so it comes when there is nothing left
        // to wait for.
        if (fromListener)
        {
            lock (consumersMonitor)
            {
                stopConnectionWhenClosed = true;
            }
        }

        CloseSessions(onlyIfStopped: true);
        if (!fromListener && !IsStarted)
        {
            StopIdleSharedConnection();
        }
    }

    // The sessions go first here as well. Once a connection is stopped, closing a session doesn't wait for a listener
    // that is on its way back to ActiveMQ, and its message would not be acknowledged. Stopping it also waits for the
    // listeners, one session after the other, under a lock that a listener may need. A listener of this container leaves
    // that to whoever closes the last session.
    private protected override void StopSharedConnectionOnShutdown()
    {
        if (SimpleMessageListener.IsCurrentFlowOf(this))
        {
            lock (consumersMonitor)
            {
                stopConnectionWhenClosed = true;
            }

            return;
        }

        CloseSessions(onlyIfStopped: false);
        base.StopSharedConnectionOnShutdown();
    }

    // Here the consumer is the subscription. It stays if stopping the connection is enough to silence it.
    private void StopTopicSubscription()
    {
        try
        {
            StopIdleSharedConnection();
        }
        finally
        {
            // A replacement closes the sessions itself: a stop waits for them here, as the connection doesn't.
            if (ReplacingConnection || IsSharedConnectionStarted)
            {
                CloseSessions(onlyIfStopped: true);
            }
        }
    }

    private void StopIdleSharedConnection()
    {
        StopSharedConnection();

        // A Start() that came in between has found the connection started.
        if (IsStarted)
        {
            StartSharedConnection();
        }
    }

    /// <summary>
    /// Registers this listener container as NMS ExceptionListener on the shared connection.
    /// </summary>
    /// <param name="connection"></param>
    protected override void PrepareSharedConnection(IConnection connection)
    {
        base.PrepareSharedConnection(connection);
        connection.ExceptionListener += OnException;
    }

    /// <summary>
    /// <see cref="IExceptionListener"/> implementation, invoked by the NMS provider in
    /// case of connection failures. Re-initializes this listener container's
    /// shared connection and its sessions and consumers.
    /// </summary>
    /// <remarks>
    /// The recovery, with the call of the <see cref="AbstractMessageListenerContainer.ExceptionListener"/>, runs on a
    /// thread of its own, so this method returns before it has ended. What goes wrong there is logged.
    /// </remarks>
    /// <param name="exception">The reported connection exception.</param>
    public void OnException(Exception exception)
    {
        connectionFailed = true;
        recoveryGivenUp = false;

        // ActiveMQ can call this on the thread that delivers a message, and both closing a session and closing a
        // connection wait for that thread.
        SimpleMessageListener.StartDetached(() => Recover(exception), "NMS connection recovery");
    }

    // On a thread of its own: no exception may leave it.
    private void Recover(Exception exception)
    {
        try
        {
            // First invoke the user-specific ExceptionListener, if any.
            InvokeExceptionListener(exception);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The ExceptionListener failed");
        }

        // now try to recover the shared Connection and all consumers...
        logger.LogInformation(exception, "Trying to recover from NMS Connection exception");

        try
        {
            lock (recoveryMonitor)
            {
                bool refreshed = false;
                while (!refreshed)
                {
                    lock (sharedConnectionMonitor)
                    {
                        // An earlier recovery, or a Start(), may have made a new connection since.
                        if (!connectionFailed)
                        {
                            break;
                        }

                        replacedByStart = false;
                        replacingConnection = true;
                    }

                    try
                    {
                        DiscardSessions();

                        // A stopped container gets a new connection with its next Start().
                        if (IsStarted)
                        {
                            WaitForSessionsOfOwnConnection();
                            RefreshConnectionUntilSuccessful();
                            refreshed = true;
                        }
                    }
                    finally
                    {
                        replacingConnection = false;
                    }

                    // The factory would connect again if the recovery went on. A Start() can still ask it to.
                    lock (sharedConnectionMonitor)
                    {
                        if (FactoryDisposed)
                        {
                            // Disposing has closed the connection, also one that an attempt has just made.
                            connectionFailed = true;
                            recoveryGivenUp = true;
                            logger.LogInformation("The ConnectionFactory has been disposed. Stopping reconnection attempts.");
                            return;
                        }
                    }

                    // A Start() that came meanwhile has left the consumers, and maybe the connection, to this thread.
                    if (!IsStarted)
                    {
                        break;
                    }
                }

                lock (sharedConnectionMonitor)
                {
                    // An override of RefreshConnectionUntilSuccessful() can leave the new connection stopped.
                    if (IsStarted)
                    {
                        StartSharedConnection();
                    }
                }

                InitializeConsumers();
                if (refreshed)
                {
                    logger.LogInformation("Successfully refreshed NMS Connection");
                }
            }
        }
        catch (Exception recoverEx)
        {
            recoveryGivenUp = true;
            logger.LogDebug(recoverEx, "Failed to recover NMS Connection");
            logger.LogError(exception, "Encountered non-recoverable Exception");
        }
    }

    /// <summary>
    /// Refresh the underlying Connection, not returning before an attempt has been
    /// successful. Called in case of a shared Connection as well as without shared
    /// Connection, so either needs to operate on the shared Connection or on a
    /// temporary Connection that just gets established for validation purposes.
    /// </summary>
    /// <remarks>
    /// The default implementation retries until it successfully established a
    /// Connection, for as long as this message listener container is active.
    /// Applies the specified recovery interval between retries.
    /// </remarks>
    protected virtual void RefreshConnectionUntilSuccessful()
    {
        TimeSpan totalTryTime = new TimeSpan();
        while (IsRunning)
        {
            try
            {
                lock (sharedConnectionMonitor)
                {
                    // After a Stop() and a Start(), the new connection is there, with sessions on it. After a Stop() or a
                    // Dispose() alone, there must be none.
                    if (!replacedByStart && IsStarted && !FactoryDisposed)
                    {
                        // Before the attempt, so that a failure of the new connection isn't missed.
                        connectionFailed = false;
                        try
                        {
                            RefreshSharedConnection();

                            // It isn't started if the old one wasn't, and failing to start it fails this attempt.
                            if (!IsSharedConnectionStarted)
                            {
                                StartSharedConnection();
                            }
                        }
                        catch (Exception)
                        {
                            // Still under the lock: a Start() that comes next must not take the old connection for sound.
                            connectionFailed = true;
                            throw;
                        }
                    }
                }

                break;
            }
            catch (Exception ex)
            {
                logger.LogInformation(ex, "Could not refresh Connection - retrying in {RecoveryInterval}", recoveryInterval);
            }

            if (totalTryTime > maxRecoveryTime)
            {
                logger.LogInformation("Could not refresh Connection after {TotalTryTime}.  Stopping reconnection attempts.", totalTryTime);
                throw new RecoveryTimeExceededException("Could not recover after " + totalTryTime);
            }

            DateTime startTime = DateTime.Now;
            SleepInBetweenRecoveryAttempts();
            TimeSpan sleepTimeSpan = DateTime.Now - startTime;
            totalTryTime += sleepTimeSpan;
        }
    }

    /// <summary>
    /// The amount of time to sleep in between recovery attempts.
    /// </summary>
    protected virtual void SleepInBetweenRecoveryAttempts()
    {
        Thread.Sleep(recoveryInterval);
    }

    /// <summary>
    /// Initialize the Sessions and MessageConsumers for this container, if it is started and has none.
    /// </summary>
    /// <exception cref="NMSException">in case of setup failure.</exception>
    protected virtual void InitializeConsumers()
    {
        List<SimpleMessageListener> created = new List<SimpleMessageListener>();
        try
        {
            // Register Sessions and MessageConsumers
            lock (consumersMonitor)
            {
                // A Stop() that waits for sessions to close gives up, now that the container is started again.
                Monitor.PulseAll(consumersMonitor);

                // Until a session is closed, its listener can be at work, and a durable subscription takes no second consumer.
                while (IsStarted && MissingConsumers > 0 && closing.Exists(MustWaitFor))
                {
                    Monitor.Wait(consumersMonitor);
                }

                // A shared connection can be running already: a consumer would get messages before the start.
                if (MissingConsumers > 0 && IsStarted && !ReplacingConnection)
                {
                    int missing = MissingConsumers;

                    // A session that its listener has asked to close, and that is still open, is used again.
                    created.AddRange(closing.FindAll(listener => listener.TryKeep()));
                    closing.RemoveAll(created.Contains);

                    while (created.Count < missing)
                    {
                        SimpleMessageListener listener = new SimpleMessageListener(this, CreateSession(SharedConnection));
                        created.Add(listener);
                        CreateListenerConsumer(listener);
                    }

                    if (listeners == null)
                    {
                        listeners = created;
                    }
                    else
                    {
                        listeners.AddRange(created);
                    }
                }
            }
        }
        catch (Exception)
        {
            // Closing waits for the listeners, which can call this container meanwhile: the lock is free here.
            CloseAndWait(created);
            throw;
        }
    }

    // Call with consumersMonitor held. A listener's Start() takes back its own session before the others are there.
    private int MissingConsumers => concurrentConsumers - (listeners?.Count ?? 0);

    private bool MustWaitFor(SimpleMessageListener listener)
    {
        // The sessions of a failed connection are only in the way of a durable subscription.
        return listener.Abandoned ? SubscriptionDurable : !listener.CloseDeferred;
    }

    /// <summary>
    /// Creates a MessageConsumer for the session of the given listener, and registers the listener with it.
    /// </summary>
    /// <param name="listener">The listener, with the session to work on.</param>
    /// <exception cref="NMSException">if thrown by NMS methods</exception>
    private void CreateListenerConsumer(SimpleMessageListener listener)
    {
        ISession session = listener.Session;
        IDestination destination = Destination;
        if (destination == null)
        {
            destination = ResolveDestinationName(session, DestinationName);
        }

        // The session closes the consumer.
        IMessageConsumer consumer = CreateConsumer(session, destination);
        consumer.Listener += listener.OnMessage;
    }

    /// <summary>
    /// Close the sessions, and with them the message consumers.
    /// </summary>
    /// <throws>NMSException if destruction failed </throws>
    protected override void DoShutdown()
    {
        CloseSessions(onlyIfStopped: false);
    }

    // Also waits for the sessions that an earlier call has begun to close, unless a listener of this container makes it.
    private void CloseSessions(bool onlyIfStopped)
    {
        lock (consumersMonitor)
        {
            if (onlyIfStopped && IsStarted)
            {
                return;
            }

            if (listeners != null)
            {
                logger.LogDebug("Closing NMS Sessions");
                Close(listeners);
                listeners = null;
            }

            if (SimpleMessageListener.IsCurrentFlowOf(this))
            {
                // One of the sessions is this listener's own, or waits for it.
                return;
            }

            while (closing.Count > 0 && !(onlyIfStopped && IsStarted))
            {
                Monitor.Wait(consumersMonitor);
            }
        }
    }

    private void CloseAndWait(List<SimpleMessageListener> unused)
    {
        lock (consumersMonitor)
        {
            Close(unused);
            while (!SimpleMessageListener.IsCurrentFlowOf(this) && unused.Exists(closing.Contains))
            {
                Monitor.Wait(consumersMonitor);
            }
        }
    }

    // Call with consumersMonitor held. Each session is closed on a thread of its own, so that none of them goes on
    // receiving while another one is waited for.
    private void Close(List<SimpleMessageListener> unused)
    {
        closing.AddRange(unused);
        unused.ForEach(listener => listener.Close());
    }

    // The connection of the sessions has failed: they are closed without waiting, and none of them is used again.
    private void DiscardSessions()
    {
        lock (consumersMonitor)
        {
            closing.ForEach(listener => listener.Abandoned = true);
            if (listeners != null)
            {
                listeners.ForEach(listener => listener.Abandoned = true);
                Close(listeners);
                listeners = null;
            }
        }
    }

    // A listener has returned that had asked for its session to be closed.
    internal void CloseDeferred(SimpleMessageListener listener)
    {
        lock (consumersMonitor)
        {
            listener.CloseIfStillDeferred();
        }
    }

    internal void OnSessionClosed(SimpleMessageListener closed)
    {
        bool stop = false;
        bool release = false;
        lock (consumersMonitor)
        {
            closing.Remove(closed);
            if (closing.Count == 0)
            {
                release = releaseConnectionWhenClosed;
                // After a shutdown, the connection is only stopped right before it is released.
                stop = stopConnectionWhenClosed && !IsStarted && (!IsShutDown || release);
                stopConnectionWhenClosed = false;
                releaseConnectionWhenClosed = false;
            }

            Monitor.PulseAll(consumersMonitor);
        }

        // This is the thread that closed the session: no exception may leave it.
        try
        {
            if (stop)
            {
                StopIdleSharedConnection();
            }

            if (release)
            {
                lock (sharedConnectionMonitor)
                {
                    // A Start() can have come since.
                    if (IsShutDown)
                    {
                        base.ReleaseSharedConnection();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not finish what was left to do after closing an NMS Session");
        }
    }

    // Closing the connection would close the session of a listener that is still at work, before its message is acknowledged.
    private protected override void ReleaseSharedConnection()
    {
        lock (consumersMonitor)
        {
            if (closing.Count > 0)
            {
                releaseConnectionWhenClosed = true;
                return;
            }
        }

        base.ReleaseSharedConnection();
    }

    /// <summary>
    /// Creates a MessageConsumer for the given Session and Destination.
    /// </summary>
    /// <param name="session">The session to create a MessageConsumer for.</param>
    /// <param name="destination">The destination to create a MessageConsumer for.</param>
    /// <returns>The new MessageConsumer</returns>
    protected virtual IMessageConsumer CreateConsumer(ISession session, IDestination destination)
    {
        // Only pass in the NoLocal flag in case of a Topic:
        // Some NMS providers, such as WebSphere MQ 6.0, throw IllegalStateException
        // in case of the NoLocal flag being specified for a Queue.

        if (PubSubDomain && destination is ITopic)
        {
            if (SubscriptionShared)
            {
                if (SubscriptionDurable)
                {
                    return session.CreateSharedDurableConsumer((ITopic) destination, SubscriptionName, MessageSelector);
                }

                return session.CreateSharedConsumer((ITopic) destination, SubscriptionName, MessageSelector);
            }

            if (SubscriptionDurable)
            {
                return session.CreateDurableConsumer((ITopic) destination, SubscriptionName, MessageSelector, PubSubNoLocal);
            }

            return session.CreateConsumer(destination, MessageSelector, PubSubNoLocal);
        }

        return session.CreateConsumer(destination, MessageSelector);
    }
}

/// <summary>
/// Passes the messages of one session to the container.
/// </summary>
internal class SimpleMessageListener : IMessageListener
{
    // The message that the current flow of execution belongs to. Threads and tasks that its handler starts carry it on,
    // also after the handler has returned: Delivery.Returned tells the two apart.
    private static readonly AsyncLocal<Delivery> s_current = new AsyncLocal<Delivery>();

    private readonly SimpleMessageListenerContainer container;
    private readonly object monitor = new object();
    private bool closeDeferred;

    public SimpleMessageListener(SimpleMessageListenerContainer container, ISession session)
    {
        this.container = container;
        Session = session;
    }

    public ISession Session { get; }

    /// <summary>
    /// Whether the connection of the session has failed. Guarded by the container.
    /// </summary>
    public bool Abandoned { get; set; }

    /// <summary>
    /// Whether the session is to be closed when the handler of this listener has returned.
    /// </summary>
    public bool CloseDeferred
    {
        get
        {
            lock (monitor)
            {
                return closeDeferred;
            }
        }
    }

    /// <summary>
    /// Whether the current flow of execution is the handling of a message by a listener of any container.
    /// </summary>
    public static bool IsInAnyHandler => Current != null;

    /// <summary>
    /// Whether the current flow of execution is the handling of a message by a listener of the given container, or work
    /// that such a handling has left behind.
    /// </summary>
    // Unlike IsInAnyHandler and Close(), this doesn't end with the handler. A provider knows a delivery by a mark that
    // such work carries on too, and AMQP refuses to stop a connection from there, so the container goes on leaving that
    // to a thread of its own.
    public static bool IsCurrentFlowOf(SimpleMessageListenerContainer container) => s_current.Value?.Listener.container == container;

    // The message that a handler is at work on in the current flow of execution, if any.
    private static Delivery Current => s_current.Value is { Returned: false } delivery ? delivery : null;

    public void OnMessage(IMessage message)
    {
        Delivery delivery = new Delivery(this);
        s_current.Value = delivery;
        try
        {
            Process(message);
        }
        finally
        {
            s_current.Value = null;
            bool close;
            lock (monitor)
            {
                delivery.Returned = true;
                close = closeDeferred;
            }

            if (close)
            {
                container.CloseDeferred(this);
            }
        }
    }

    private void Process(IMessage message)
    {
        bool exposeResource = container.ExposeListenerSession;
        if (exposeResource)
        {
            TransactionSynchronizationManager.BindResource(
                container.ConnectionFactory, new LocallyExposedNmsResourceHolder(Session));
        }

        try
        {
            container.ExecuteListener(Session, message);
        }
        finally
        {
            if (exposeResource)
            {
                TransactionSynchronizationManager.UnbindResource(container.ConnectionFactory);
            }
        }
    }

    /// <summary>
    /// Has the session closed, without waiting for it. If the handler of this listener makes the call, this happens after
    /// the handler has returned.
    /// </summary>
    public void Close()
    {
        lock (monitor)
        {
            if (Current?.Listener == this)
            {
                closeDeferred = true;
                return;
            }
        }

        BeginClose();
    }

    /// <summary>
    /// Takes back a close that waits for the handler to return.
    /// </summary>
    /// <returns><c>true</c> if the session stays open and can be used on.</returns>
    public bool TryKeep()
    {
        return !Abandoned && TakeDeferredClose();
    }

    public void CloseIfStillDeferred()
    {
        if (TakeDeferredClose())
        {
            BeginClose();
        }
    }

    private bool TakeDeferredClose()
    {
        lock (monitor)
        {
            bool deferred = closeDeferred;
            closeDeferred = false;
            return deferred;
        }
    }

    private void BeginClose() => StartDetached(CloseSession, "NMS session close");

    /// <summary>
    /// Runs on a thread that knows nothing of the caller: ActiveMQ doesn't wait for the end of a delivery, with its
    /// acknowledgement, when a close comes from the flow of execution of that delivery.
    /// </summary>
    public static void StartDetached(ThreadStart run, string name)
    {
        AsyncFlowControl? flow = ExecutionContext.IsFlowSuppressed() ? null : ExecutionContext.SuppressFlow();
        try
        {
            new Thread(run) { IsBackground = true, Name = name }.Start();
        }
        finally
        {
            flow?.Undo();
        }
    }

    // Closes the session itself. A CachedSession would go back to its cache instead, with a consumer that still
    // receives. The session comes first, and not the consumer: closing it lets the provider finish the message it is
    // delivering and give the others back, while ActiveMQ acknowledges a message when its consumer is closed just
    // before the listener gets it.
    private void CloseSession()
    {
        try
        {
            NmsUtils.CloseSession(ConnectionFactoryUtils.GetTargetSession(Session));
        }
        finally
        {
            container.OnSessionClosed(this);
        }
    }

    private sealed class Delivery
    {
        public Delivery(SimpleMessageListener listener) => Listener = listener;

        public SimpleMessageListener Listener { get; }

        public volatile bool Returned;
    }
}
