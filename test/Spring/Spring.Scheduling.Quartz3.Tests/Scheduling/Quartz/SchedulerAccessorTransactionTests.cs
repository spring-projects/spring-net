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

using System.Collections.Concurrent;
using FakeItEasy;
using NUnit.Framework;
using Quartz;
using Quartz.Impl.Triggers;
using Spring.Transaction;

namespace Spring.Scheduling.Quartz;

/// <summary>
/// Registering jobs and triggers in a Spring transaction has to stay on one thread: Spring binds the transaction to it, and
/// Quartz completes its asynchronous calls on other threads.
/// </summary>
[TestFixture]
public class SchedulerAccessorTransactionTests
{
    private ConcurrentQueue<string> _calls;
    private IScheduler _scheduler;
    private RecordingTransactionManager _transactionManager;
    private AccessorForTest _accessor;

    [SetUp]
    public void SetUp()
    {
        _calls = new ConcurrentQueue<string>();
        _scheduler = A.Fake<IScheduler>();
        A.CallTo(() => _scheduler.GetJobDetail(A<JobKey>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete<IJobDetail>("GetJobDetail", null));
        A.CallTo(() => _scheduler.GetTrigger(A<TriggerKey>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete<ITrigger>("GetTrigger", null));
        A.CallTo(() => _scheduler.AddJob(A<IJobDetail>._, A<bool>._, A<bool>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete("AddJob", true));
        A.CallTo(() => _scheduler.AddCalendar(A<string>._, A<ICalendar>._, A<bool>._, A<bool>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete("AddCalendar", true));
        A.CallTo(() => _scheduler.ScheduleJob(A<ITrigger>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete("ScheduleJob", DateTimeOffset.UtcNow));

        _transactionManager = new RecordingTransactionManager();
        _accessor = new AccessorForTest(_scheduler)
        {
            TransactionManager = _transactionManager,
            JobDetails = [JobBuilder.Create<NoOpJob>().WithIdentity("job").Build()],
            Calendars = new Dictionary<string, ICalendar> { ["calendar"] = A.Fake<ICalendar>() },
            Triggers =
            [
                new SimpleTriggerImpl { Key = new TriggerKey("first"), JobKey = new JobKey("job") },
                new SimpleTriggerImpl { Key = new TriggerKey("second"), JobKey = new JobKey("job") }
            ]
        };
    }

    [Test]
    public void TheTransactionIsCommittedOnTheThreadThatBeganIt()
    {
        int thread = Environment.CurrentManagedThreadId;

        _accessor.Register().GetAwaiter().GetResult();

        Assert.That(_transactionManager.Begun, Is.EqualTo(thread));
        Assert.That(_transactionManager.Committed, Is.EqualTo(thread));
        Assert.That(_transactionManager.RolledBack, Is.Null);
        Assert.That(_calls, Is.EqualTo(new[]
        {
            "GetJobDetail on " + thread, "AddJob on " + thread, "AddCalendar on " + thread,
            "GetTrigger on " + thread, "ScheduleJob on " + thread, "GetTrigger on " + thread, "ScheduleJob on " + thread
        }));
    }

    [Test]
    public void TheTransactionIsRolledBackOnTheThreadThatBeganIt()
    {
        A.CallTo(() => _scheduler.ScheduleJob(A<ITrigger>._, A<CancellationToken>._))
            .ReturnsLazily(() => Complete<DateTimeOffset>("ScheduleJob", default, new InvalidOperationException("the store failed")));
        int thread = Environment.CurrentManagedThreadId;

        Task registration = _accessor.Register();

        Assert.That(registration.IsFaulted, Is.True, "the exception is in the task, as it is for an async method");
        Assert.That(() => registration.GetAwaiter().GetResult(),
            Throws.InstanceOf<SchedulerException>().With.Message.Contains("the store failed"));
        Assert.That(_transactionManager.RolledBack, Is.EqualTo(thread));
        Assert.That(_transactionManager.Committed, Is.Null);
    }

    // Completes on a new thread, which also runs what awaits the call.
    private Task<T> Complete<T>(string name, T result, Exception exception = null)
    {
        _calls.Enqueue(name + " on " + Environment.CurrentManagedThreadId);
        var source = new TaskCompletionSource<T>();
        new Thread(() =>
        {
            Thread.Sleep(10);
            if (exception == null)
            {
                source.SetResult(result);
            }
            else
            {
                source.SetException(exception);
            }
        })
        {
            IsBackground = true
        }.Start();
        return source.Task;
    }

    private sealed class NoOpJob : IJob
    {
        public Task Execute(IJobExecutionContext context) => Task.CompletedTask;
    }

    private sealed class AccessorForTest(IScheduler scheduler) : SchedulerAccessor
    {
        public Task Register() => RegisterJobsAndTriggers();

        protected override IScheduler GetScheduler() => scheduler;
    }

    private sealed class RecordingTransactionManager : IPlatformTransactionManager
    {
        public int? Begun { get; private set; }

        public int? Committed { get; private set; }

        public int? RolledBack { get; private set; }

        public ITransactionStatus GetTransaction(ITransactionDefinition definition)
        {
            Begun = Environment.CurrentManagedThreadId;
            return A.Fake<ITransactionStatus>();
        }

        public void Commit(ITransactionStatus transactionStatus) => Committed = Environment.CurrentManagedThreadId;

        public void Rollback(ITransactionStatus transactionStatus) => RolledBack = Environment.CurrentManagedThreadId;
    }
}
