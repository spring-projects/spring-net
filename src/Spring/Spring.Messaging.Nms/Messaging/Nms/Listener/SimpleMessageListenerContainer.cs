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
    //   replaces it; while it is stopped, or after the recovery has given up, the next Start() does. No sessions are
    //   created meanwhile, and a connection of its own is closed only after the sessions, because closing it closes them
    //   without waiting.
    // - One thread at a time is at work: only it connects, starts and replaces the connection, and creates sessions. It
    //   gives its turn to others while it waits for sessions to close, and a recovery between two attempts.
    // - A session, live or closing: a closing one has a thread of its own that closes it, or waits for its listener to
    //   return (deferred), which Start() can take back. Only OnSessionClosed() removes it.
    // - A listener's call changes the state and returns. What can wait for the connection, or for that listener, is done
    //   on a thread of its own, which goes by the state it finds, or by whoever closes the last session.
    // Stop() and Shutdown() don't wait for a connection that is being made: they leave the thread at work what they would
    // have done to it. Nothing waits for a listener, and no connection or session is used, while gate is held.

    // One for each session with its consumer; null while there are none.
    private List<SimpleMessageListener> listeners;

    // Those that are no longer used, until their sessions are closed.
    private readonly List<SimpleMessageListener> closing = new List<SimpleMessageListener>();

    // What is left to do when sessions have been closed.
    private bool stopConnectionWhenClosed;
    private bool releaseConnectionWhenClosed;

    // What a Stop() or a Shutdown() has left to the thread at work.
    private bool stopConnectionOwed;

    // The thread at work, if any, and how often it has taken its turn.
    private Thread worker;
    private int turns;

    // What the thread at work is busy with, for those that have to wait for it.
    private bool creatingConsumer;
    private bool registeringListener;

    // The failures that the provider has reported, and how many of them a new connection has made good.
    private int reportedFailures;
    private int restoredFailures;

    // The recovery has stopped without a new connection, so the next Start() connects.
    private volatile bool recoveryGivenUp;

    // Set by a RefreshConnectionUntilSuccessful() that returns without a connection. One recovery runs at a time.
    private bool refreshAbandoned;
    private readonly object recoveryMonitor = new object();

    // The calls of DoStop(), by which a Start() sees one that came while it connected. Guarded by lifecycleMonitor.
    private int stops;

    // SingleConnectionFactory.Disposals at the last Start().
    private int factoryDisposals;

    // Guards the fields above, unless they say otherwise.
    private readonly object gate = new object();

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
        EnterWork();
        try
        {
            EstablishSharedConnection();
            InitializeConsumers();
        }
        finally
        {
            LeaveWork();
        }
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

        // A Stop() that comes from here on goes first.
        int stopsBefore;
        lock (lifecycleMonitor)
        {
            stopsBefore = stops;
        }

        NoteFactoryDisposals();

        // A Shutdown() that a listener called can have left the release of the connection to its last session.
        lock (gate)
        {
            releaseConnectionWhenClosed = false;
        }

        EnterWork();
        try
        {
            bool connected;
            try
            {
                // A container that runs has a recovery of its own for a failed connection, unless that has given up.
                connected = Connect(() => StartUnlessStopped(stopsBefore), replaceFailed: !IsStarted || recoveryGivenUp);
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
        finally
        {
            LeaveWork();
        }
    }

    // What DoStart() of the base class does, unless a Stop() has come while it connected.
    private void StartUnlessStopped(int stopsBefore)
    {
        EstablishSharedConnection();
        lock (lifecycleMonitor)
        {
            if (stops != stopsBefore)
            {
                return;
            }

            MarkStarted();
        }

        StartSharedConnection();
    }

    // Whatever closes or stops the connection can be waiting for the listener that calls, so this takes no lock of it.
    private void StartFromListener()
    {
        NoteFactoryDisposals();

        bool wasStopped;
        lock (gate)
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
            Monitor.PulseAll(gate);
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

            EnterWork();
            try
            {
                if (Connect(ConnectAndStart, replaceFailedConnection))
                {
                    InitializeConsumers();
                }
            }
            finally
            {
                LeaveWork();
            }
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

        void ConnectAndStart()
        {
            EstablishSharedConnection();
            StartSharedConnection();
        }
    }

    // Connects, for the thread at work. With replaceFailed, a connection that has failed gets a new one in its place.
    // Returns false if a Shutdown() came first: the caller then creates nothing.
    private bool Connect(Action start, bool replaceFailed)
    {
        bool replace = replaceFailed && ConnectionFailed;
        if (replace)
        {
            // A subscription to a topic can have stayed open, and no recovery may have come to it yet.
            DiscardSessions();
            WaitForSessionsOfOwnConnection();
        }

        bool connected = StartUnlessShutDown(() =>
        {
            int failures = Volatile.Read(ref reportedFailures);

            // Another Start() can have made the new connection while this one waited.
            if (replace && ConnectionFailed)
            {
                DiscardSharedConnection();
            }

            start();

            if (replace)
            {
                MarkRestored(failures);
                recoveryGivenUp = false;
            }
        });

        // A Stop() can have come before the connection was started.
        if (connected && !IsStarted)
        {
            lock (gate)
            {
                stopConnectionOwed = true;
            }
        }

        return connected;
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

    private bool ConnectionFailed => Volatile.Read(ref reportedFailures) != Volatile.Read(ref restoredFailures);

    // For the thread at work, with the number of failures reported before it connected.
    private void MarkRestored(int failures)
    {
        if (failures > restoredFailures)
        {
            Volatile.Write(ref restoredFailures, failures);
        }
    }

    // Otherwise the connection is the one that a SingleConnectionFactory shares, which this container never closes.
    private bool HasOwnConnection => ConnectionFactory is not SingleConnectionFactory;

    private void NoteFactoryDisposals()
    {
        Volatile.Write(ref factoryDisposals, (ConnectionFactory as SingleConnectionFactory)?.Disposals ?? 0);
    }

    private bool FactoryDisposed =>
        ConnectionFactory is SingleConnectionFactory factory && factory.Disposals != Volatile.Read(ref factoryDisposals);

    // Takes this thread's turn to work on the connection and the sessions, waiting for the one that has it.
    private void EnterWork()
    {
        lock (gate)
        {
            while (worker != null && worker != Thread.CurrentThread)
            {
                Monitor.Wait(gate);
            }

            worker = Thread.CurrentThread;
            turns++;
        }
    }

    // Ends the turn, after doing what a Stop() or a Shutdown() has left to this thread meanwhile.
    private void LeaveWork()
    {
        while (true)
        {
            lock (gate)
            {
                if (turns > 1 || !stopConnectionOwed)
                {
                    if (--turns == 0)
                    {
                        worker = null;
                        Monitor.PulseAll(gate);
                    }

                    return;
                }

                stopConnectionOwed = false;
            }

            StopOwedConnection();
        }
    }

    // No exception may leave this: the call that wanted the connection stopped has returned.
    private void StopOwedConnection()
    {
        try
        {
            // A Start() can have come since. Shutdown() stops and closes a connection of its own itself.
            if (IsStarted || (IsShutDown && HasOwnConnection))
            {
                return;
            }

            lock (gate)
            {
                // Once a connection is stopped, closing a session doesn't wait for its listener: the last close stops it.
                if (closing.Count > 0 && (!PubSubDomain || SubscriptionDurable))
                {
                    stopConnectionWhenClosed = true;
                    return;
                }
            }

            StopSharedConnection();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not stop the shared NMS Connection");
        }
    }

    // Stops the shared connection of a stopped container. While another thread is at work, that one does it before its
    // turn ends, and this call returns: it can be connecting, which takes as long as the broker does.
    private void StopConnectionOrLeaveIt()
    {
        lock (gate)
        {
            if (worker != null && worker != Thread.CurrentThread)
            {
                stopConnectionOwed = true;
                return;
            }

            worker = Thread.CurrentThread;
            turns++;
        }

        try
        {
            if (!IsStarted)
            {
                StopSharedConnection();
            }
        }
        finally
        {
            LeaveWork();
        }
    }

    // Closing a connection closes its sessions too, and doesn't wait for one that is being closed already: the listener
    // at work on it would lose its session before its message is acknowledged. A shared connection isn't closed here.
    private void WaitForSessionsOfOwnConnection()
    {
        if (!HasOwnConnection)
        {
            return;
        }

        lock (gate)
        {
            WaitForSessions(() => closing.Count > 0);
        }
    }

    // Call with gate held. Waiting for a session to close can take as long as its listener, so a thread that is at work
    // gives its turn to others meanwhile, and takes it again afterwards.
    private void WaitForSessions(Func<bool> mustWait)
    {
        int taken = worker == Thread.CurrentThread ? turns : 0;
        while (mustWait() || (taken > 0 && worker != null && worker != Thread.CurrentThread))
        {
            if (taken > 0 && worker == Thread.CurrentThread)
            {
                worker = null;
                turns = 0;
                Monitor.PulseAll(gate);
            }

            Monitor.Wait(gate);
        }

        if (taken > 0)
        {
            worker = Thread.CurrentThread;
            turns = taken;
        }
    }

    /// <summary>
    /// Closes the sessions with their consumers, and stops the shared connection. Returns when the listeners have finished
    /// the messages they are processing, except when a listener of this container makes the call.
    /// </summary>
    /// <remarks>
    /// It doesn't wait for a connection that is being made, which is stopped once it is there. It does wait for the
    /// consumer of a durable subscription that is being created.
    /// </remarks>
    protected override void DoStop()
    {
        lock (lifecycleMonitor)
        {
            stops++;
            MarkStopped();
        }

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
            lock (gate)
            {
                stopConnectionWhenClosed = true;
            }
        }

        CloseSessions(onlyIfStopped: true);
        if (!fromListener && !IsStarted)
        {
            StopConnectionOrLeaveIt();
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
            lock (gate)
            {
                stopConnectionWhenClosed = true;
            }

            return;
        }

        CloseSessions(onlyIfStopped: false);
        if (HasOwnConnection)
        {
            // This waits for a connection that is being made, as releasing it does: until it is closed, the broker can
            // refuse the next container with the same client id, which may come from the broker URI alone.
            base.StopSharedConnectionOnShutdown();
        }
        else
        {
            StopConnectionOrLeaveIt();
        }
    }

    // Here the consumer is the subscription. It stays if stopping the connection is enough to silence it.
    private void StopTopicSubscription()
    {
        bool delivers;
        lock (gate)
        {
            delivers = listeners != null || creatingConsumer;
        }

        bool own = HasOwnConnection;
        try
        {
            if (own && delivers)
            {
                // Only stopping the connection silences these consumers, so this waits for the thread at work.
                EnterWork();
                try
                {
                    if (!IsStarted)
                    {
                        StopSharedConnection();
                    }
                }
                finally
                {
                    LeaveWork();
                }
            }
            else
            {
                StopConnectionOrLeaveIt();
            }
        }
        finally
        {
            // A shared connection goes on, and a failed one is replaced: a stop closes the sessions and waits for them.
            if (!own || ConnectionFailed || (delivers && IsSharedConnectionStarted))
            {
                CloseSessions(onlyIfStopped: true);
            }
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
        Interlocked.Increment(ref reportedFailures);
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
                while (DiscardSessionsOfFailedConnection())
                {
                    // A stopped container gets a new connection with its next Start().
                    if (IsStarted)
                    {
                        refreshed = ReplaceFailedConnection();
                        break;
                    }

                    // A Start() that came meanwhile has left the consumers, and maybe the connection, to this thread.
                    if (!IsStarted)
                    {
                        break;
                    }
                }

                EnterWork();
                try
                {
                    // An override of RefreshConnectionUntilSuccessful() can leave the new connection stopped.
                    if (IsStarted && !ConnectionFailed)
                    {
                        StartSharedConnection();
                    }

                    InitializeConsumers();
                }
                finally
                {
                    LeaveWork();
                }

                if (refreshed)
                {
                    logger.LogInformation("Successfully refreshed NMS Connection");
                }
            }
        }
        catch (Exception recoverEx)
        {
            recoveryGivenUp = ConnectionFailed;
            logger.LogDebug(recoverEx, "Failed to recover NMS Connection");
            logger.LogError(exception, "Encountered non-recoverable Exception");
        }
    }

    // False if there is nothing to recover from: an earlier recovery, or a Start(), has made a new connection.
    private bool DiscardSessionsOfFailedConnection()
    {
        EnterWork();
        try
        {
            if (!ConnectionFailed)
            {
                return false;
            }

            DiscardSessions();
            return true;
        }
        finally
        {
            LeaveWork();
        }
    }

    // For the recovery. Returns false if it has stopped without a new connection.
    private bool ReplaceFailedConnection()
    {
        WaitForSessionsOfOwnConnection();
        int failures = Volatile.Read(ref reportedFailures);
        refreshAbandoned = false;
        RefreshConnectionUntilSuccessful();
        if (refreshAbandoned)
        {
            recoveryGivenUp = ConnectionFailed;
            return false;
        }

        // An override can have made the new connection without calling the base method.
        EnterWork();
        try
        {
            MarkRestored(failures);
        }
        finally
        {
            LeaveWork();
        }

        return true;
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
                TryToRefreshConnection();
                return;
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

        refreshAbandoned = true;
    }

    // One attempt of the recovery, as the thread at work.
    private void TryToRefreshConnection()
    {
        EnterWork();
        try
        {
            lock (sharedConnectionMonitor)
            {
                // A Start() can have made the new connection. After a Stop() or a Dispose(), there must be none.
                if (!ConnectionFailed)
                {
                    return;
                }

                if (!IsStarted)
                {
                    refreshAbandoned = true;
                    return;
                }

                if (FactoryDisposed)
                {
                    StopRefreshingForDisposedFactory();
                    return;
                }

                int failures = Volatile.Read(ref reportedFailures);
                RefreshSharedConnection();

                // It isn't started if the old one wasn't, and failing to start it fails this attempt.
                if (!IsSharedConnectionStarted)
                {
                    StartSharedConnection();
                }

                if (FactoryDisposed)
                {
                    // It was disposed while this connected, so nothing else closes the new connection.
                    ((SingleConnectionFactory) ConnectionFactory).ResetSharedConnection(SharedConnection);
                    DiscardSharedConnection();
                    StopRefreshingForDisposedFactory();
                    return;
                }

                MarkRestored(failures);
            }
        }
        finally
        {
            LeaveWork();
        }
    }

    private void StopRefreshingForDisposedFactory()
    {
        logger.LogInformation("The ConnectionFactory has been disposed. Stopping reconnection attempts.");
        refreshAbandoned = true;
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
        SimpleMessageListener unregistered = null;
        EnterWork();
        try
        {
            // Register Sessions and MessageConsumers
            lock (gate)
            {
                // A Stop() that waits for sessions to close gives up, now that the container is started again.
                Monitor.PulseAll(gate);

                // Until a session is closed, its listener can be at work, and a durable subscription takes no second consumer.
                WaitForSessions(() => IsStarted && MissingConsumers > 0 && closing.Exists(MustWaitFor));

                // A session that its listener has asked to close, and that is still open, is used again.
                if (MissingConsumers > 0 && IsStarted && !ConnectionFailed)
                {
                    created.AddRange(closing.FindAll(listener => listener.TryKeep()));
                    closing.RemoveAll(created.Contains);
                    created.ForEach(AddListener);
                }
            }

            while (true)
            {
                lock (gate)
                {
                    // A shared connection can be running already: a consumer would get messages before the start.
                    if (MissingConsumers <= 0 || !IsStarted || ConnectionFailed)
                    {
                        break;
                    }

                    creatingConsumer = true;
                }

                unregistered = new SimpleMessageListener(this, CreateSession(SharedConnection));
                created.Add(unregistered);
                CreateListenerConsumer(unregistered);
                unregistered = null;
            }
        }
        catch (Exception)
        {
            // Closing waits for the listeners, which can call this container meanwhile: the lock is free here.
            CloseAndWait(created, unregistered);
            throw;
        }
        finally
        {
            LeaveWork();
        }
    }

    // Call with gate held. A listener's Start() takes back its own session before the others are there.
    private int MissingConsumers => concurrentConsumers - (listeners?.Count ?? 0);

    // Call with gate held.
    private void AddListener(SimpleMessageListener listener)
    {
        listeners ??= new List<SimpleMessageListener>();
        listeners.Add(listener);
    }

    private bool MustWaitFor(SimpleMessageListener listener)
    {
        // The sessions of a failed connection are only in the way of a durable subscription.
        return listener.Abandoned ? SubscriptionDurable : !listener.CloseDeferred;
    }

    /// <summary>
    /// Creates a MessageConsumer for the session of the given listener, and registers the listener with it, unless the
    /// container has been stopped meanwhile: then the session is closed.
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

        // A Stop() either sees the listener being registered and waits for it, or keeps it from being registered.
        bool wanted;
        lock (gate)
        {
            wanted = KeepsNewSession;
            registeringListener = wanted;
        }

        if (wanted)
        {
            consumer.Listener += listener.OnMessage;
        }

        lock (gate)
        {
            creatingConsumer = false;
            registeringListener = false;

            // A listener's Stop() doesn't wait, so one can have come since.
            if (wanted && KeepsNewSession)
            {
                AddListener(listener);
            }
            else
            {
                listener.Abandoned = ConnectionFailed;
                Close(new List<SimpleMessageListener> { listener });
            }

            Monitor.PulseAll(gate);
        }
    }

    // A topic without a durable subscription keeps its consumer over a Stop(), if stopping the connection silences it.
    private bool KeepsNewSession =>
        !IsShutDown && !ConnectionFailed && (IsStarted || (PubSubDomain && !SubscriptionDurable && HasOwnConnection));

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
        bool fromListener = SimpleMessageListener.IsCurrentFlowOf(this);

        // Until the broker has answered a request for a consumer, it can refuse another one: of the same durable
        // subscription, or with the client id of a connection of its own that is about to be closed.
        bool refusesAnother = SubscriptionDurable || (IsShutDown && HasOwnConnection);

        lock (gate)
        {
            if (onlyIfStopped && IsStarted)
            {
                return;
            }

            // A hook of the thread at work can make this call, and can't wait for that thread.
            while (!fromListener && worker != Thread.CurrentThread && !(onlyIfStopped && IsStarted)
                   && (registeringListener || (creatingConsumer && refusesAnother)))
            {
                Monitor.Wait(gate);
            }

            if (listeners != null)
            {
                logger.LogDebug("Closing NMS Sessions");
                Close(listeners);
                listeners = null;
            }

            if (fromListener)
            {
                // One of the sessions is this listener's own, or waits for it.
                return;
            }

            while (closing.Count > 0 && !(onlyIfStopped && IsStarted))
            {
                Monitor.Wait(gate);
            }
        }
    }

    // For the sessions of a start that has failed.
    private void CloseAndWait(List<SimpleMessageListener> created, SimpleMessageListener unregistered)
    {
        bool fromListener = SimpleMessageListener.IsCurrentFlowOf(this);
        lock (gate)
        {
            creatingConsumer = false;
            registeringListener = false;

            // Not those that a Stop() has begun to close meanwhile.
            List<SimpleMessageListener> unused = created.FindAll(
                listener => listener == unregistered || (listeners != null && listeners.Contains(listener)));
            if (listeners != null)
            {
                listeners.RemoveAll(unused.Contains);
                if (listeners.Count == 0)
                {
                    listeners = null;
                }
            }

            Close(unused);
            Monitor.PulseAll(gate);
            WaitForSessions(() => !fromListener && created.Exists(closing.Contains));
        }
    }

    // Call with gate held. Each session is closed on a thread of its own, so that none of them goes on receiving while
    // another one is waited for.
    private void Close(List<SimpleMessageListener> unused)
    {
        closing.AddRange(unused);
        unused.ForEach(listener => listener.Close());
    }

    // The connection of the sessions has failed: they are closed without waiting, and none of them is used again.
    private void DiscardSessions()
    {
        lock (gate)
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
        lock (gate)
        {
            listener.CloseIfStillDeferred();
        }
    }

    internal void OnSessionClosed(SimpleMessageListener closed)
    {
        bool stop = false;
        bool release = false;
        lock (gate)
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

            Monitor.PulseAll(gate);
        }

        // This is the thread that closed the session: no exception may leave it.
        try
        {
            if (stop)
            {
                if (release)
                {
                    // It is released next, so stopping it can't be left to another thread.
                    StopSharedConnection();
                }
                else
                {
                    StopConnectionOrLeaveIt();
                }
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
        bool own = HasOwnConnection;
        lock (gate)
        {
            if (closing.Count > 0)
            {
                releaseConnectionWhenClosed = true;
                return;
            }

            // Releasing a shared connection does nothing to it, so there is no need to wait while it is being made.
            if (!own && worker != null && worker != Thread.CurrentThread)
            {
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
