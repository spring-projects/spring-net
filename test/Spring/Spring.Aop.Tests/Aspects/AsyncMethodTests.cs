using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using AopAlliance.Aop;
using AopAlliance.Intercept;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Aop;
using Spring.Aop.Framework;
using Spring.Aspects.Exceptions;
using Spring.Aspects.Logging;

namespace Spring.Aspects;

/// <summary>
/// After-returning and throws advice, <see cref="RetryAdvice"/>, <see cref="ExceptionHandlerAdvice"/> and
/// <see cref="SimpleLoggingAdvice"/> wait for the work of a method that returns a task, and treat its end like the end of a
/// synchronous method.
/// </summary>
[TestFixture]
public class AsyncMethodTests
{
    /// <summary>What the method returns.</summary>
    public enum Returns
    {
        Task,
        TaskOfInt,
        ValueTask,
        ValueTaskOfInt
    }

    /// <summary>How the method fails.</summary>
    public enum Fails
    {
        AfterAnAwait,
        BeforeTheFirstAwait,
        WithACancellation,
        WithACancellationAfterAnAwait,
        WithoutATask
    }

    public interface IService
    {
        Task Do();
        Task<int> Get();
        ValueTask DoValue();
        ValueTask<int> GetValue();
        Task<T> Generic<T>(T value);
        object Undeclared();
        IAsyncEnumerable<int> Stream();
    }

    /// <summary>Each call makes the next attempt, and the last one again when there are no more.</summary>
    public class Service(params Func<Task<int>>[] attempts) : IService
    {
        public int Calls { get; private set; }

        private Task<int> Next() => attempts[Math.Min(Calls++, attempts.Length - 1)]();

        public Task Do() => Next();

        public Task<int> Get() => Next();

        public ValueTask DoValue() => new(Next());

        public ValueTask<int> GetValue() => new(Next());

        public async Task<T> Generic<T>(T value)
        {
            await Next().ConfigureAwait(false);
            return value;
        }

        public object Undeclared() => Next();

        public async IAsyncEnumerable<int> Stream()
        {
            yield return await Next().ConfigureAwait(false);
        }
    }

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    private readonly TimeoutException _timeout = new("no answer");

    private static T ThrowingMethod<T>(Exception exception) => throw exception;

    private Func<Task<int>> Failing(Fails fails) => fails switch
    {
        Fails.AfterAnAwait => async () =>
        {
            await Task.Delay(1).ConfigureAwait(false);
            return ThrowingMethod<int>(_timeout);
        }
        ,
        Fails.BeforeTheFirstAwait => async () =>
        {
            ThrowingMethod<int>(_timeout);
            return await Task.FromResult(0).ConfigureAwait(false);
        }
        ,
        Fails.WithACancellation => () => Task.FromCanceled<int>(new CancellationToken(true)),
        Fails.WithACancellationAfterAnAwait => async () =>
        {
            await Task.Delay(1).ConfigureAwait(false);
            new CancellationToken(true).ThrowIfCancellationRequested();
            return 0;
        }
        ,
        _ => () => ThrowingMethod<Task<int>>(_timeout)
    };

    private static Func<Task<int>> Succeeding(bool afterAnAwait) => afterAnAwait
        ? async () =>
        {
            await Task.Delay(1).ConfigureAwait(false);
            return 42;
        }
    : () => Task.FromResult(42);

    private static IService Advised(IService service, params IAdvice[] advices)
    {
        var factory = new ProxyFactory(service);
        foreach (IAdvice advice in advices)
        {
            factory.AddAdvice(advice);
        }

        return (IService) factory.GetProxy();
    }

    private static Task Call(IService service, Returns returns) => returns switch
    {
        Returns.Task => service.Do(),
        Returns.TaskOfInt => service.Get(),
        Returns.ValueTask => service.DoValue().AsTask(),
        _ => service.GetValue().AsTask()
    };

    private static async Task AssertResult(Task task, int expected)
    {
        await task;
        if (task is Task<int> withResult)
        {
            Assert.That(await withResult, Is.EqualTo(expected));
        }
    }

    /// <summary>The caller gets the exception of the method as if there were no advice.</summary>
    private async Task AssertFailsAsWithoutAdvice(IService service, Returns returns, Fails fails)
    {
        if (fails == Fails.WithoutATask)
        {
            Assert.That(() => { Call(service, returns); }, ThrowsTheTimeout());
            return;
        }

        await AssertTaskFails(Call(service, returns), fails);
    }

    private async Task AssertTaskFails(Task task, Fails fails)
    {
        bool cancelled = fails is Fails.WithACancellation or Fails.WithACancellationAfterAnAwait;
        await Assert.ThatAsync(() => task, cancelled ? Throws.InstanceOf<OperationCanceledException>() : ThrowsTheTimeout());
        Assert.That(task.Status, Is.EqualTo(cancelled ? TaskStatus.Canceled : TaskStatus.Faulted));
    }

    private NUnit.Framework.Constraints.IResolveConstraint ThrowsTheTimeout()
    {
        return Throws.Exception.SameAs(_timeout).And.Property(nameof(Exception.StackTrace)).Contains(nameof(ThrowingMethod));
    }

    private sealed class Sleeps
    {
        public ConcurrentQueue<TimeSpan> Durations { get; } = new();

        public void Sleep(TimeSpan duration) => Durations.Enqueue(duration);
    }

    private static RetryAdvice Retry(string rule, RetryAdvice.SleepHandler sleep = null)
    {
        RetryAdvice advice = sleep == null ? new RetryAdvice() : new RetryAdvice(sleep);
        advice.RetryExpression = rule;
        advice.AfterPropertiesSet();
        return advice;
    }

    private static ExceptionHandlerAdvice Handle(params object[] handlers)
    {
        var advice = new ExceptionHandlerAdvice { ExceptionHandlers = handlers };
        advice.AfterPropertiesSet();
        return advice;
    }

    private const string RetryEveryFailure = "on exception name TimeoutException,Canceled retry 3x delay 7s";

    [Test]
    public async Task RetryRepeatsAFailedMethod([Values] Returns returns, [Values] Fails fails, [Values] bool succeedsAfterAnAwait)
    {
        var sleeps = new Sleeps();
        var service = new Service(Failing(fails), Failing(fails), Succeeding(succeedsAfterAnAwait));

        await AssertResult(Call(Advised(service, Retry(RetryEveryFailure, sleeps.Sleep)), returns), 42);

        Assert.That(service.Calls, Is.EqualTo(3));
        Assert.That(sleeps.Durations, Is.EqualTo(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7) }));
    }

    [Test]
    public async Task RetryGivesTheLastFailureToTheCaller([Values] Returns returns, [Values] Fails fails)
    {
        var service = new Service(Failing(fails));

        await AssertTaskFails(Call(Advised(service, Retry(RetryEveryFailure, _ => { })), returns), fails);

        Assert.That(service.Calls, Is.EqualTo(3));
    }

    [Test]
    public async Task RetryLeavesAFailureWithoutARuleAlone(
        [Values] Returns returns,
        [Values] Fails fails,
        [Values("on exception name IOException retry 3x delay 7s", "on exception (#e.NoSuchProperty) retry 3x delay 7s")] string rule)
    {
        var service = new Service(Failing(fails));

        await AssertFailsAsWithoutAdvice(Advised(service, Retry(rule, _ => { })), returns, fails);

        Assert.That(service.Calls, Is.EqualTo(1));
    }

    [Test]
    public async Task RetryWithARateCountsTheAttempts()
    {
        var sleeps = new Sleeps();
        var service = new Service(Failing(Fails.WithoutATask), Failing(Fails.AfterAnAwait), Failing(Fails.WithoutATask), Succeeding(true));

        await AssertResult(Advised(service, Retry("on exception name TimeoutException retry 4x rate (1*#n)", sleeps.Sleep)).Get(), 42);

        Assert.That(sleeps.Durations, Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3) }));
    }

    [TestCase("(#nothing.Length)")]
    [TestCase("(0 - 5)")]
    public async Task RetryWaitsOneSecondWhenTheRateIsWrong(string rate)
    {
        var service = new Service(Failing(Fails.AfterAnAwait), Succeeding(true));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        await AssertResult(Advised(service, Retry("on exception name TimeoutException retry 2x rate " + rate)).Get(), 42);

        Assert.That(watch.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(0.9)));
    }

    [Test]
    public async Task RetryDoesNotBlockTheCallerWhileItWaits([Values] Fails fails)
    {
        IService service = Advised(new Service(Failing(fails)), Retry("on exception name TimeoutException,Canceled retry 2x delay 1h"));
        Task<int> pending = null;

        Task call = Task.Run(() => { pending = service.Get(); });

        Assert.That(await Task.WhenAny(call, Task.Delay(s_patience)), Is.SameAs(call));
        Assert.That(pending.IsCompleted, Is.False);
    }

    [Test]
    public async Task RetryRunsTheLaterAdviceAgain()
    {
        var calls = 0;
        var service = new Service(Failing(Fails.AfterAnAwait), Succeeding(true));

        await AssertResult(Advised(service, Retry(RetryEveryFailure, _ => { }), new Interceptor(invocation =>
        {
            calls++;
            return invocation.Proceed();
        })).Get(), 42);

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task ALaterAttemptThatThrowsACancellationCancelsTheTask([Values] Returns returns)
    {
        var cancelled = new OperationCanceledException("stopped", new CancellationToken(true));
        var service = new Service(Failing(Fails.AfterAnAwait), () => ThrowingMethod<Task<int>>(cancelled));

        Task task = Call(Advised(service, Retry("on exception name TimeoutException retry 3x delay 7s", _ => { })), returns);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(cancelled));
        Assert.That(task.Status, Is.EqualTo(TaskStatus.Canceled));
        Assert.That(service.Calls, Is.EqualTo(2));
    }

    [Test]
    public async Task ALaterAttemptThatReturnsNoTaskFails([Values(Returns.Task, Returns.TaskOfInt)] Returns returns)
    {
        var service = new Service(Failing(Fails.AfterAnAwait), () => null);

        Task task = Call(Advised(service, Retry("on exception name TimeoutException retry 3x delay 7s", _ => { })), returns);

        await Assert.ThatAsync(() => task, Throws.InvalidOperationException.With.Message.Contains("Service." + MethodOf(returns)));
        Assert.That(service.Calls, Is.EqualTo(2));
    }

    private const string EveryFailure = "on exception name TimeoutException,Canceled ";

    [Test]
    public async Task ReturnGivesTheValueInsteadOfTheFailure([Values] Returns returns, [Values] Fails fails)
    {
        await AssertResult(Call(Advised(new Service(Failing(fails)), Handle(EveryFailure + "return 5")), returns), 5);
    }

    [Test]
    public async Task ReturnCanGiveATask([Values] Returns returns, [Values] Fails fails)
    {
        var handler = new ValueHandler(Task.FromResult(5));

        await AssertResult(Call(Advised(new Service(Failing(fails)), Handle(handler)), returns), 5);
    }

    [Test]
    public async Task SwallowGivesTheDefaultValue(
        [Values] Returns returns,
        [Values] Fails fails,
        [Values("swallow", "execute #method.Name", "return null")] string action)
    {
        await AssertResult(Call(Advised(new Service(Failing(fails)), Handle(EveryFailure + action)), returns), 0);
    }

    [Test]
    public async Task ReturnOfAnotherTypeFails()
    {
        Task<int> task = Advised(new Service(Failing(Fails.AfterAnAwait)), Handle(EveryFailure + "return 'five'")).Get();

        await Assert.ThatAsync(() => task, Throws.TypeOf<InvalidCastException>());
    }

    [Test]
    public async Task TranslationReachesTheCaller([Values] Returns returns, [Values] Fails fails)
    {
        IService service = Advised(new Service(Failing(fails)), Handle(EveryFailure + "wrap System.InvalidOperationException 'translated'"));

        if (fails == Fails.WithoutATask)
        {
            Assert.That(() => { Call(service, returns); }, Throws.InvalidOperationException.With.InnerException.SameAs(_timeout));
            return;
        }

        Task task = Call(service, returns);
        await Assert.ThatAsync(() => task, Throws.InvalidOperationException.With.Message.EqualTo("translated").And.InnerException.Not.Null);
    }

    [Test]
    public async Task AFailureThatNoRuleHandlesReachesTheCaller(
        [Values] Returns returns,
        [Values] Fails fails,
        [Values("on exception name IOException swallow", EveryFailure + "log 'failed'", EveryFailure + "return #nothing.Length", "on exception (#e.NoSuchProperty) swallow")] string rule)
    {
        await AssertFailsAsWithoutAdvice(Advised(new Service(Failing(fails)), Handle(rule)), returns, fails);
    }

    [Test]
    public async Task AMistakeInARuleIsLogged([Values] Fails fails)
    {
        ILoggerFactory original = LogManager.LoggerFactory;
        var logs = new ExceptionHandlerAspectIntegrationTests.CapturingLoggerFactory();
        LogManager.LoggerFactory = logs;
        ExceptionHandlerAdvice advice;
        try
        {
            advice = Handle(EveryFailure + "return #nothing.Length");
        }
        finally
        {
            LogManager.LoggerFactory = original;
        }

        await AssertFailsAsWithoutAdvice(Advised(new Service(Failing(fails)), advice), Returns.TaskOfInt, fails);

        Assert.That(logs.LoggerEvents, Has.One.Property("Level").EqualTo(LogLevel.Error));
    }

    private async Task<int> FailingInATargetInvocationException()
    {
        await Task.Delay(1).ConfigureAwait(false);
        return (int) typeof(AsyncMethodTests).GetMethod(nameof(ThrowingMethod), BindingFlags.NonPublic | BindingFlags.Static)
            .MakeGenericMethod(typeof(int)).Invoke(null, [_timeout]);
    }

    [Test]
    public async Task ExceptionHandlerSeesTheExceptionInATargetInvocationException([Values] bool matches)
    {
        string rule = matches ? "on exception name TimeoutException return 5" : "on exception name IOException return 5";
        Task<int> task = Advised(new Service(FailingInATargetInvocationException), Handle(rule)).Get();

        if (matches)
        {
            Assert.That(await task, Is.EqualTo(5));
        }
        else
        {
            await AssertTaskFails(task, Fails.AfterAnAwait);
        }
    }

    [Test]
    public async Task AfterReturningAdviceRunsWhenTheWorkHasSucceeded([Values] Returns returns)
    {
        var release = new TaskCompletionSource<int>();
        var advice = new AfterReturning();
        Task task = Call(Advised(new Service(() => release.Task), advice), returns);
        Assert.That(advice.Results, Is.Empty);

        release.SetResult(42);
        await AssertResult(task, 42);

        object result = advice.Results.Single();
        Assert.That(result, Is.InstanceOf(typeof(IService).GetMethod(MethodOf(returns)).ReturnType));
        await AssertResult(result switch
        {
            ValueTask valueTask => valueTask.AsTask(),
            ValueTask<int> valueTask => valueTask.AsTask(),
            _ => (Task) result
        }, 42);
    }

    private static string MethodOf(Returns returns) => returns switch
    {
        Returns.Task => nameof(IService.Do),
        Returns.TaskOfInt => nameof(IService.Get),
        Returns.ValueTask => nameof(IService.DoValue),
        _ => nameof(IService.GetValue)
    };

    [Test]
    public async Task AfterReturningAdviceDoesNotRunAfterAFailure([Values] Returns returns, [Values] Fails fails)
    {
        var advice = new AfterReturning();

        await AssertFailsAsWithoutAdvice(Advised(new Service(Failing(fails)), advice), returns, fails);

        Assert.That(advice.Results, Is.Empty);
    }

    [Test]
    public async Task AnExceptionOfAfterReturningAdviceIsInTheTask([Values] Returns returns, [Values] bool afterAnAwait)
    {
        var refused = new InvalidOperationException("refused");
        Task task = Call(Advised(new Service(Succeeding(afterAnAwait)), new AfterReturning(refused)), returns);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(refused));
    }

    [Test]
    public async Task ThrowsAdviceSeesTheFailure([Values] Returns returns, [Values] Fails fails)
    {
        var advice = new ThrowsAdvice();

        await AssertFailsAsWithoutAdvice(Advised(new Service(Failing(fails)), advice), returns, fails);

        Assert.That(advice.Exceptions.Single(), fails is Fails.WithACancellation or Fails.WithACancellationAfterAnAwait
            ? Is.InstanceOf<OperationCanceledException>()
            : Is.SameAs(_timeout));
    }

    [Test]
    public async Task ThrowsAdviceSeesTheExceptionInATargetInvocationException()
    {
        var advice = new ThrowsAdvice();

        await AssertTaskFails(Advised(new Service(FailingInATargetInvocationException), advice).Get(), Fails.AfterAnAwait);

        Assert.That(advice.Exceptions, Is.EqualTo(new[] { _timeout }));
    }

    [Test]
    public async Task ThrowsAdviceDoesNotRunAfterASuccess([Values] Returns returns, [Values] bool afterAnAwait)
    {
        var advice = new ThrowsAdvice();

        await AssertResult(Call(Advised(new Service(Succeeding(afterAnAwait)), advice), returns), 42);

        Assert.That(advice.Exceptions, Is.Empty);
    }

    [Test]
    public async Task AnExceptionOfThrowsAdviceReplacesTheFailure([Values] Returns returns)
    {
        var refused = new InvalidOperationException("refused");
        Task task = Call(Advised(new Service(Failing(Fails.AfterAnAwait)), new ThrowsAdvice(refused)), returns);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(refused));
    }

    /// <summary>Each advice in a state in which it does nothing but wait.</summary>
    private static IEnumerable<TestCaseData> AdviceThatOnlyWaits()
    {
        yield return new TestCaseData(new AfterReturning()).SetArgDisplayNames("after returning");
        yield return new TestCaseData(new ThrowsAdvice()).SetArgDisplayNames("throws");
        yield return new TestCaseData(Retry("on exception name IOException retry 3x delay 7s", _ => { })).SetArgDisplayNames("retry");
        yield return new TestCaseData(Handle("on exception name IOException swallow")).SetArgDisplayNames("exception handler");
        yield return new TestCaseData(Logging()).SetArgDisplayNames("logging");
    }

    private static SimpleLoggingAdvice Logging()
    {
        ILogger log = A.Fake<ILogger>();
        A.CallTo(() => log.IsEnabled(A<LogLevel>._)).Returns(true);
        return new SimpleLoggingAdvice(log);
    }

    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public async Task AllExceptionsOfATaskReachTheCaller(IAdvice advice)
    {
        var second = new InvalidOperationException("second");
        Task<int>[] parts = [Failing(Fails.AfterAnAwait)(), Task.FromException<int>(second)];
        IService service = Advised(new Service(() => Joined(parts)), advice);

        Task task = service.Get();
        await Task.WhenAny(task);

        Assert.That(task.Exception.InnerExceptions, Is.EqualTo(new Exception[] { _timeout, second }));

        static Task<int> Joined(Task<int>[] parts)
        {
            var joined = new TaskCompletionSource<int>();
            Task.WhenAll(parts).ContinueWith(all => joined.SetException(all.Exception.InnerExceptions), TaskScheduler.Default);
            return joined.Task;
        }
    }

    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public void ATaskThatHasSucceededIsHandedOnAsItIs(IAdvice advice)
    {
        Task<int> done = Task.FromResult(42);
        IService service = Advised(new Service(() => done), advice);

        Assert.That(service.Do(), Is.SameAs(done));
        Assert.That(service.Get(), Is.SameAs(done));
        Assert.That(service.GetValue().IsCompletedSuccessfully, Is.True);
    }

    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public void ANullTaskIsHandedOnAsItIs(IAdvice advice)
    {
        IService service = Advised(new Service(() => null), advice);

        Assert.That(service.Do(), Is.Null);
        Assert.That(service.Get(), Is.Null);
    }

    /// <summary>
    /// An application can log the failures of tasks that it has started and forgotten. The advice has looked at the
    /// failure, but that doesn't count.
    /// </summary>
    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public void AFailureThatTheCallerIgnoresIsReportedAsUnobserved(IAdvice advice)
    {
        var reported = new ConcurrentQueue<Exception>();
        EventHandler<UnobservedTaskExceptionEventArgs> report = (_, e) =>
        {
            foreach (Exception exception in e.Exception.InnerExceptions)
            {
                reported.Enqueue(exception);
            }
        };

        var expected = new List<Exception>();
        TaskScheduler.UnobservedTaskException += report;
        try
        {
            foreach (Returns returns in Enum.GetValues(typeof(Returns)))
            {
                expected.Add(CallAndForget(returns, failsAtOnce: true));
                expected.Add(CallAndForget(returns, failsAtOnce: false));
            }

            // the caller's task can end on a thread of the pool, after the call that made it fail has returned
            SpinWait.SpinUntil(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return expected.All(reported.Contains);
            }, TimeSpan.FromSeconds(10));
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= report;
        }

        Assert.That(reported.Where(expected.Contains), Is.EquivalentTo(expected));

        // not inlined, so that nothing refers to the task afterwards
        [MethodImpl(MethodImplOptions.NoInlining)]
        Exception CallAndForget(Returns returns, bool failsAtOnce)
        {
            var failure = new TimeoutException($"{returns}, fails at once: {failsAtOnce}");
            var work = new TaskCompletionSource<int>();
            if (failsAtOnce)
            {
                work.SetException(failure);
            }

            Call(Advised(new Service(() => work.Task), advice), returns);
            work.TrySetException(failure);
            return failure;
        }
    }

    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public async Task AGenericMethodKeepsItsResult(IAdvice advice)
    {
        IService service = Advised(new Service(Succeeding(true)), advice);

        Assert.That(await service.Generic("Ada"), Is.EqualTo("Ada"));
        Assert.That(await service.Generic(7), Is.EqualTo(7));
    }

    [TestCaseSource(nameof(AdviceThatOnlyWaits))]
    public void ATaskOfAnotherTypeIsNotHandedToTheCaller(IAdvice advice)
    {
        var pending = new TaskCompletionSource<string>();
        IService service = Advised(new Service(), advice, new Interceptor(_ => pending.Task));

        Assert.That(() => { service.Get(); }, Throws.TypeOf<InvalidCastException>());
    }

    [Test]
    public async Task AMethodThatDoesNotDeclareATaskIsSynchronous()
    {
        var advice = new AfterReturning();
        IService service = Advised(new Service(Failing(Fails.AfterAnAwait)), advice, new ThrowsAdvice(), Retry(RetryEveryFailure, _ => { }), Handle(EveryFailure + "swallow"));

        Assert.That(advice.Results, Is.Empty);
        var task = (Task<int>) service.Undeclared();
        Assert.That(advice.Results.Single(), Is.SameAs(task));
        await AssertTaskFails(task, Fails.AfterAnAwait);
    }

    [Test]
    public async Task AnAsyncStreamIsHandedOnAsItIs()
    {
        var advice = new AfterReturning();
        var target = new Service(Failing(Fails.AfterAnAwait));
        IService service = Advised(target, advice, Retry(RetryEveryFailure, _ => { }), Handle(EveryFailure + "swallow"));

        IAsyncEnumerable<int> stream = service.Stream();
        Assert.That(advice.Results.Single(), Is.SameAs(stream));

        await using IAsyncEnumerator<int> enumerator = stream.GetAsyncEnumerator();
        await Assert.ThatAsync(async () => await enumerator.MoveNextAsync(), Throws.Exception.SameAs(_timeout));
        Assert.That(target.Calls, Is.EqualTo(1));
    }

    /// <summary>A caller that blocks its only thread until the task is done, as in the user interface or on ASP.NET.</summary>
    [Test]
    public void ACallerThatBlocksItsContextGetsTheResult([Values] Returns returns, [Values] Fails fails)
    {
        var context = new BlockedContext();
        var service = new Service(Failing(fails), Failing(fails), Succeeding(true));
        IService advised = Advised(service, new AfterReturning(), new ThrowsAdvice(), Handle("on exception name IOException swallow"), Logging(),
            Retry("on exception name TimeoutException,Canceled retry 3x delay 1ms"));
        Task task = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            task = Call(advised, returns);
            Task.WaitAny([task], s_patience);
        });

        thread.Start();
        thread.Join();

        Assert.That(context.Posts, Is.Zero);
        Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
    }

    private sealed class BlockedContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback d, object state) => Interlocked.Increment(ref _posts);
    }

    private sealed class Interceptor(Func<IMethodInvocation, object> invoke) : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => invoke(invocation);
    }

    private sealed class AfterReturning(Exception exception = null) : IAfterReturningAdvice
    {
        public ConcurrentQueue<object> Results { get; } = new();

        void IAfterReturningAdvice.AfterReturning(object returnValue, MethodInfo method, object[] args, object target)
        {
            Results.Enqueue(returnValue);
            if (exception != null)
            {
                throw exception;
            }
        }
    }

    public sealed class ThrowsAdvice(Exception exception = null) : IThrowsAdvice
    {
        public ConcurrentQueue<Exception> Exceptions { get; } = new();

        public void AfterThrowing(Exception thrown)
        {
            Exceptions.Enqueue(thrown);
            if (exception != null)
            {
                throw exception;
            }
        }
    }

    private sealed class ValueHandler(object value) : AbstractExceptionHandler(["TimeoutException", "Canceled"])
    {
        public override object HandleException(IDictionary<string, object> callContextDictionary) => value;
    }
}
