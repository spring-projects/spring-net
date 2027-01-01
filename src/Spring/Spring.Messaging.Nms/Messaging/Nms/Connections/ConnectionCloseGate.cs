#region License

/*
 * Copyright © 2002-2027 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      https://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#endregion

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Apache.NMS;
using Microsoft.Extensions.Logging;
using Spring.Messaging.Nms.Listener;
using Spring.Messaging.Nms.Support;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// Keeps this library from closing a shared connection and one of its sessions at the same time. ActiveMQ takes the
/// locks of the two in opposite orders then, and both calls hang for ever.
/// </summary>
/// <remarks>
/// Session closes run side by side. The close of the connection waits until none runs, and lets new ones through while
/// it waits, as a handler that one of them waits for may close another session; while it runs, they wait. No wait is
/// longer than <see cref="Limit"/>, as other providers have other orders: the call then goes on without the gate.
/// </remarks>
internal sealed class ConnectionCloseGate
{
    private static readonly ILogger<ConnectionCloseGate> Log = LogManager.GetLogger<ConnectionCloseGate>();

    private static readonly ConditionalWeakTable<IConnection, ConnectionCloseGate> s_connections = new ConditionalWeakTable<IConnection, ConnectionCloseGate>();
    private static readonly ConditionalWeakTable<ISession, ConnectionCloseGate> s_sessions = new ConditionalWeakTable<ISession, ConnectionCloseGate>();

    // The gate of the close that the current flow of execution is inside. It can't wait for itself.
    private static readonly AsyncLocal<ConnectionCloseGate> s_entered = new AsyncLocal<ConnectionCloseGate>();

    private readonly object monitor = new object();
    private int sessionCloses;

    // Completed when the running close of the connection ends; null while none runs.
    private TaskCompletionSource<bool> connectionClose;

    /// <summary>
    /// The longest that a close waits for another one.
    /// </summary>
    public TimeSpan Limit { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The gate of the given connection, which is the provider's own and not a wrapper.
    /// </summary>
    public static ConnectionCloseGate Of(IConnection connection) => s_connections.GetValue(connection, _ => new ConnectionCloseGate());

    /// <summary>
    /// Notes that the session belongs to the connection of this gate, for <see cref="Close(ISession)"/>.
    /// </summary>
    public void Register(ISession session)
    {
        ISession target = session == null ? null : ConnectionFactoryUtils.GetTargetSession(session);
        if (target != null)
        {
            s_sessions.GetValue(target, _ => this);
        }
    }

    // A wrapper closes what it wraps. Not a CachedSession: it goes back to its cache, and closes its target through here.
    private static bool TryFind(ISession session, out ConnectionCloseGate gate)
    {
        ISession target = session is CachedSession ? session : ConnectionFactoryUtils.GetTargetSession(session);
        gate = null;
        return target != null && s_sessions.TryGetValue(target, out gate);
    }

    /// <summary>
    /// Closes a session, waiting first for a close of its connection to end.
    /// </summary>
    public static void Close(ISession session) => End(session, static ending => ending.Close());

    /// <summary>
    /// Disposes a session, waiting first for a close of its connection to end.
    /// </summary>
    public static void Dispose(ISession session) => End(session, static ending => ending.Dispose());

    private static void End(ISession session, Action<ISession> end)
    {
        if (!TryFind(session, out ConnectionCloseGate gate))
        {
            end(session);
            return;
        }

        Task running = gate.TryEnterSessionClose();
        if (running != null)
        {
            gate.CheckWait(running.Wait(gate.Limit));
            gate.EnterSessionClose();
        }

        ConnectionCloseGate outer = s_entered.Value;
        s_entered.Value = gate;
        try
        {
            end(session);
        }
        finally
        {
            s_entered.Value = outer;
            gate.ExitSessionClose();
        }
    }

    /// <summary>
    /// Closes a session, waiting first for a close of its connection to end.
    /// </summary>
    public static async Task CloseAsync(ISession session)
    {
        if (!TryFind(session, out ConnectionCloseGate gate))
        {
            await session.CloseAsync().Awaiter();
            return;
        }

        Task running = gate.TryEnterSessionClose();
        if (running != null)
        {
            using CancellationTokenSource delay = new CancellationTokenSource();
            Task first = await Task.WhenAny(running, Task.Delay(gate.Limit, delay.Token)).Awaiter();
            delay.Cancel();
            gate.CheckWait(first == running);
            gate.EnterSessionClose();
        }

        // Undone when this method returns, so the caller's flow is not marked.
        s_entered.Value = gate;
        try
        {
            await session.CloseAsync().Awaiter();
        }
        finally
        {
            gate.ExitSessionClose();
        }
    }

    /// <summary>
    /// Closes the connection, waiting first for the closes of its sessions that run.
    /// </summary>
    public void CloseConnection(IConnection connection)
    {
        TaskCompletionSource<bool> closing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ConnectionCloseGate outer = s_entered.Value;
        lock (monitor)
        {
            // AMQP's close of a session waits for the handler that is at work on it, so a close of the connection that
            // a handler makes can't wait for one.
            if (outer != this && !SimpleMessageListener.IsInAnyHandler)
            {
                Stopwatch waited = Stopwatch.StartNew();
                while (sessionCloses > 0)
                {
                    TimeSpan left = Limit - waited.Elapsed;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(monitor, left))
                    {
                        CheckWait(sessionCloses == 0);
                        break;
                    }
                }
            }

            connectionClose = closing;
        }

        s_entered.Value = this;
        try
        {
            connection.Close();
        }
        finally
        {
            s_entered.Value = outer;
            lock (monitor)
            {
                if (connectionClose == closing)
                {
                    connectionClose = null;
                }
            }

            closing.SetResult(true);
        }
    }

    // Enters and returns null, or returns what to wait for first.
    private Task TryEnterSessionClose()
    {
        lock (monitor)
        {
            if (connectionClose != null && s_entered.Value != this)
            {
                return connectionClose.Task;
            }

            sessionCloses++;
            return null;
        }
    }

    // Also while the connection closes: after the limit, the close of a session goes on.
    private void EnterSessionClose()
    {
        lock (monitor)
        {
            sessionCloses++;
        }
    }

    private void ExitSessionClose()
    {
        lock (monitor)
        {
            sessionCloses--;
            Monitor.PulseAll(monitor);
        }
    }

    private void CheckWait(bool ended)
    {
        if (!ended)
        {
            Log.LogWarning("Going on with a close of an NMS connection or session after waiting {Limit} for another one", Limit);
        }
    }
}
