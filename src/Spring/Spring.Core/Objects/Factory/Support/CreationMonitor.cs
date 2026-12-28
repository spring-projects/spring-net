/*
 * Copyright 2002-2026 the original author or authors.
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

using System.Threading;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Enters the locks under which the container creates and destroys objects, and knows which thread does it and which one
/// waits.
/// </summary>
/// <remarks>
/// <para>
/// Each singleton has a lock of its own, which its creator keeps while it creates what the singleton needs. Two
/// threads that start a circle at different places therefore take the locks in different orders. A thread that has an
/// alternative to waiting says so with <see cref="BeginAttempt"/>, and gets an exception when its wait would never end.
/// All other threads wait as with <c>lock</c>.
/// </para>
/// <para>
/// Threads and locks are only recorded for a creation and for a longer wait, so threads that look up objects at the same
/// time don't get into each other's way.
/// </para>
/// </remarks>
internal static class CreationMonitor
{
    /// <summary>
    /// How long a thread that may give up tries to get a lock under which no object is created.
    /// </summary>
    private static readonly TimeSpan s_tryInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// How long a wait stays unrecorded. A thread that only looks something up leaves the lock long before that.
    /// </summary>
    private static readonly TimeSpan s_shortWait = TimeSpan.FromMilliseconds(1);

    // Guards both dictionaries, so that a circle found in them exists at that moment. Nothing else runs under it.
    // It is pulsed for a new wait, which can close a circle, and for the end of a creation.
    private static readonly object s_sync = new object();
    private static readonly Dictionary<object, int> s_creators = new Dictionary<object, int>();
    private static readonly Dictionary<int, object> s_waits = new Dictionary<int, object>();

    [ThreadStatic] private static Attempt t_attempt;

    /// <summary>
    /// Enters the lock, as <see cref="Monitor.Enter(object, ref bool)"/> does.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The wait would never end, and the thread may give up waiting for this lock. See <see cref="Attempt.GaveUp"/>.
    /// </exception>
    public static void Enter(object monitor, ref bool lockTaken)
    {
        Monitor.TryEnter(monitor, ref lockTaken);
        if (!lockTaken)
        {
            Monitor.TryEnter(monitor, s_shortWait, ref lockTaken);
        }

        if (lockTaken)
        {
            return;
        }

        int thread = Environment.CurrentManagedThreadId;
        lock (s_sync)
        {
            s_waits[thread] = monitor;
            Monitor.PulseAll(s_sync);
        }

        try
        {
            Attempt attempt = t_attempt;
            if (attempt == null || !ReferenceEquals(attempt.Monitor, monitor))
            {
                Monitor.Enter(monitor, ref lockTaken);
                return;
            }

            while (!lockTaken)
            {
                lock (s_sync)
                {
                    while (s_creators.ContainsKey(monitor))
                    {
                        if (WaitsForItself(thread))
                        {
                            // in the same step, so that only one thread of a circle gives up
                            s_waits.Remove(thread);
                            throw attempt.GiveUp();
                        }

                        Monitor.Wait(s_sync);
                    }
                }

                // The lock is free in a moment. If another thread gets it and creates the object, look for a circle again.
                Monitor.TryEnter(monitor, s_tryInterval, ref lockTaken);
            }
        }
        finally
        {
            lock (s_sync)
            {
                s_waits.Remove(thread);
            }
        }
    }

    /// <summary>
    /// Lets the current thread give up waiting for one lock, until <see cref="EndAttempt"/>.
    /// </summary>
    public static Attempt BeginAttempt(object monitor)
    {
        return t_attempt = new Attempt(monitor, t_attempt);
    }

    /// <summary>
    /// Ends what <see cref="BeginAttempt"/> started.
    /// </summary>
    public static void EndAttempt(Attempt attempt)
    {
        t_attempt = attempt.Outer;
    }

    /// <summary>
    /// Whether the exception only says that the current thread gave up, and is no error.
    /// </summary>
    public static bool IsGivenUp(Exception exception)
    {
        return t_attempt != null && t_attempt.GaveUp(exception);
    }

    /// <summary>
    /// Records that the current thread, which has the lock, starts to create or destroy objects and can need other locks.
    /// </summary>
    public static void BeginCreation(object monitor)
    {
        lock (s_sync)
        {
            s_creators[monitor] = Environment.CurrentManagedThreadId;
        }
    }

    /// <summary>
    /// Ends what <see cref="BeginCreation"/> started. The thread still has the lock.
    /// </summary>
    public static void EndCreation(object monitor)
    {
        lock (s_sync)
        {
            s_creators.Remove(monitor);
            Monitor.PulseAll(s_sync);
        }
    }

    private static bool WaitsForItself(int thread)
    {
        int next = thread;

        // a circle of other threads has no end, so take no more steps than there are waits
        for (int i = 0; i < s_waits.Count; i++)
        {
            if (!s_waits.TryGetValue(next, out object monitor) || !s_creators.TryGetValue(monitor, out next))
            {
                return false;
            }

            if (next == thread)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// An attempt to get an object, during which the thread may give up waiting for its lock.
    /// </summary>
    public sealed class Attempt
    {
        private Exception _givenUp;

        public Attempt(object monitor, Attempt outer)
        {
            Monitor = monitor;
            Outer = outer;
        }

        public object Monitor { get; }

        public Attempt Outer { get; }

        public Exception GiveUp()
        {
            _givenUp = new InvalidOperationException("Waiting for this object would never end, because its creator waits for the current thread.");
            return _givenUp;
        }

        public bool GaveUp(Exception exception) => ReferenceEquals(exception, _givenUp);
    }
}
