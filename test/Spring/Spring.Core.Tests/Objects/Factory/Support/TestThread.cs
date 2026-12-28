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
using NUnit.Framework;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Runs an action on a thread of its own, and can tell when that thread waits for another one.
/// </summary>
internal sealed class TestThread
{
    /// <summary>
    /// After this time a thread that has not come to the expected point counts as stuck.
    /// </summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Thread _thread;
    private object _result;
    private Exception _exception;

    private TestThread(Func<object> action)
    {
        _thread = new Thread(() =>
        {
            try
            {
                _result = action();
            }
            catch (Exception ex)
            {
                _exception = ex;
            }
        })
        {
            IsBackground = true
        };
    }

    public static TestThread Start(Func<object> action)
    {
        var thread = new TestThread(action);
        thread._thread.Start();
        return thread;
    }

    /// <summary>
    /// Returns when the thread waits for another one, and fails when it ends or goes on instead.
    /// </summary>
    public void AssertBlocks()
    {
        // It can wait for a moment on its way, and a thread that waits looks up now and then. So it has to be found
        // waiting clearly more often than running.
        int found = 0;
        bool blocks = SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(5);
            found = (_thread.ThreadState & ThreadState.WaitSleepJoin) != 0 ? found + 1 : Math.Max(found - 1, 0);
            return found == 10 || !_thread.IsAlive;
        }, Limit);

        Assert.That(blocks && _thread.IsAlive, Is.True, $"The thread doesn't wait. Its result: {_exception ?? _result}");
    }

    /// <summary>
    /// Waits for the end of the action and returns its result.
    /// </summary>
    public object GetResult()
    {
        Exception exception = GetException();
        Assert.That(exception, Is.Null);
        return _result;
    }

    /// <summary>
    /// Waits for the end of the action and returns the exception it ended with, or <c>null</c>.
    /// </summary>
    public Exception GetException()
    {
        Assert.That(_thread.Join(Limit), Is.True, "deadlock");
        return _exception;
    }
}
