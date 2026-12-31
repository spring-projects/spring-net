using System.Threading.Tasks.Sources;
using AopAlliance.Aop;
using AopAlliance.Intercept;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using Spring.Aop.Interceptor;
using Spring.Aop.Target;
using Spring.Aspects;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// A method that returns a task goes on with its target after it has returned. A proxy therefore releases the target of
/// a target source that isn't static when the work has ended.
/// </summary>
[TestFixture]
public class AsyncReleaseTargetTests
{
    /// <summary>What the method returns.</summary>
    public enum Returns
    {
        Task,
        TaskOfInt,
        ValueTask,
        ValueTaskOfInt
    }

    /// <summary>How the proxy reaches the target.</summary>
    public enum ProxyKind
    {
        Composition,
        AdvisedComposition,
        Decorator,
        AdvisedDecorator
    }

    public interface IWorker
    {
        Task Do(Task<int> work);
        Task<int> Get(Task<int> work);
        ValueTask DoValue(Task<int> work);
        ValueTask<int> GetValue(Task<int> work);
        ValueTask<int> Forward(ValueTask<int> work);
        T Echo<T>(T value);
        Task<T> Later<T>(Task<T> work);
        Task<int> Next(Queue<Task<int>> attempts);
        object Undeclared(Task<int> work);
        IAsyncEnumerable<int> Stream(Task<int> work);
    }

    public class Worker : IWorker
    {
        public virtual async Task Do(Task<int> work) => await work.ConfigureAwait(false);

        public virtual async Task<int> Get(Task<int> work) => await work.ConfigureAwait(false);

        public virtual async ValueTask DoValue(Task<int> work) => await work.ConfigureAwait(false);

        public virtual async ValueTask<int> GetValue(Task<int> work) => await work.ConfigureAwait(false);

        public virtual ValueTask<int> Forward(ValueTask<int> work) => work;

        public virtual T Echo<T>(T value) => value;

        public virtual async Task<T> Later<T>(Task<T> work) => await work.ConfigureAwait(false);

        public virtual async Task<int> Next(Queue<Task<int>> attempts) => await attempts.Dequeue().ConfigureAwait(false);

        public virtual object Undeclared(Task<int> work) => work;

        public virtual async IAsyncEnumerable<int> Stream(Task<int> work)
        {
            yield return await work.ConfigureAwait(false);
        }
    }

    private sealed class CountingTargetSource(bool isStatic = false) : ITargetSource
    {
        private readonly Worker _worker = new();
        private int _releases;

        public int Gets { get; private set; }

        public int Releases => Volatile.Read(ref _releases);

        public Exception ReleaseFailure { get; set; }

        public Type TargetType => typeof(Worker);

        public bool IsStatic => isStatic;

        public object GetTarget()
        {
            Gets++;
            return _worker;
        }

        public void ReleaseTarget(object target)
        {
            Assert.That(target, Is.SameAs(_worker));
            Interlocked.Increment(ref _releases);
            if (ReleaseFailure != null)
            {
                throw ReleaseFailure;
            }
        }
    }

    /// <summary>An advice that is still at work when the method's work has ended.</summary>
    private sealed class LingeringInterceptor(Task after) : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => Linger((Task) invocation.Proceed());

        private async Task Linger(Task work)
        {
            await work.ConfigureAwait(false);
            await after.ConfigureAwait(false);
        }
    }

    /// <summary>Gives its result once, as the source of a pooled <see cref="ValueTask{TResult}"/> does.</summary>
    private sealed class OneTimeSource(Task<int> work) : IValueTaskSource<int>
    {
        public int Results { get; private set; }

        public int GetResult(short token)
        {
            Results++;
            return work.GetAwaiter().GetResult();
        }

        public ValueTaskSourceStatus GetStatus(short token)
        {
            return work.IsCompleted ? ValueTaskSourceStatus.Succeeded : ValueTaskSourceStatus.Pending;
        }

        public void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            work.ContinueWith(_ => continuation(state), TaskScheduler.Default);
        }
    }

    /// <summary>Can't be read: it has been used up, or something else waits for it already.</summary>
    private sealed class UsedUpSource(bool pending) : IValueTaskSource<int>
    {
        public int GetResult(short token) => throw new InvalidOperationException("used up");

        public ValueTaskSourceStatus GetStatus(short token)
        {
            return pending ? ValueTaskSourceStatus.Pending : throw new InvalidOperationException("used up");
        }

        public void OnCompleted(Action<object> continuation, object state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            throw new InvalidOperationException("has a continuation");
        }
    }

    /// <summary>A context whose thread is blocked: it never runs what is posted to it.</summary>
    private sealed class BlockedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object state)
        {
        }
    }

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    private static IWorker CreateProxy(ITargetSource targetSource, ProxyKind kind, IAdvice advice = null)
    {
        var factory = new ProxyFactory { TargetSource = targetSource };
        if (kind is ProxyKind.Decorator or ProxyKind.AdvisedDecorator)
        {
            factory.ProxyTargetType = true;
        }
        else
        {
            factory.AddInterface(typeof(IWorker));
        }

        if (advice != null || kind is ProxyKind.AdvisedComposition or ProxyKind.AdvisedDecorator)
        {
            factory.AddAdvice(advice ?? new NopInterceptor());
        }

        return (IWorker) factory.GetProxy();
    }

    /// <summary>Calls the method and gives what it returns as a task.</summary>
    private static Task Call(IWorker worker, Returns returns, Task<int> work) => returns switch
    {
        Returns.Task => worker.Do(work),
        Returns.TaskOfInt => worker.Get(work),
        Returns.ValueTask => worker.DoValue(work).AsTask(),
        Returns.ValueTaskOfInt => worker.GetValue(work).AsTask(),
        _ => throw new ArgumentOutOfRangeException(nameof(returns))
    };

    private static void AssertResult(Task task, Returns returns)
    {
        if (returns is Returns.TaskOfInt or Returns.ValueTaskOfInt)
        {
            Assert.That(((Task<int>) task).Result, Is.EqualTo(42));
        }
    }

    [Test]
    public async Task ReleasesTheTargetWhenTheWorkHasSucceeded([Values] ProxyKind kind, [Values] Returns returns)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();

        Task call = Call(proxy, returns, work.Task);
        Assert.That(targetSource.Releases, Is.Zero, "released while the method works");

        work.SetResult(42);
        await call;

        Assert.That(targetSource.Releases, Is.EqualTo(1));
        AssertResult(call, returns);
    }

    [Test]
    public async Task ReleasesTheTargetWhenTheWorkHasFailed([Values] ProxyKind kind, [Values] Returns returns)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();
        var failure = new InvalidOperationException("boom");

        Task call = Call(proxy, returns, work.Task);
        Assert.That(targetSource.Releases, Is.Zero, "released while the method works");

        work.SetException(failure);

        await Assert.ThatAsync(() => call, Throws.Exception.SameAs(failure));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task ReleasesTheTargetWhenTheWorkIsCancelled([Values] ProxyKind kind, [Values] Returns returns)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Task call = Call(proxy, returns, work.Task);
        Assert.That(targetSource.Releases, Is.Zero, "released while the method works");

        work.TrySetCanceled(cancellation.Token);

        await Assert.ThatAsync(() => call, Throws.InstanceOf<OperationCanceledException>()
            .With.Property(nameof(OperationCanceledException.CancellationToken)).EqualTo(cancellation.Token));
        Assert.That(call.IsCanceled, Is.True);
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task ReleasesAtOnceWhenTheWorkHasEnded([Values] ProxyKind kind, [Values] Returns returns)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);

        Task call = Call(proxy, returns, Task.FromResult(42));

        Assert.That(targetSource.Releases, Is.EqualTo(1));
        await call;
        AssertResult(call, returns);
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task HandlesAGenericMethodByWhatItReturns([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);

        Assert.That(proxy.Echo(5), Is.EqualTo(5));
        Assert.That(proxy.Echo("text"), Is.EqualTo("text"));
        Assert.That(proxy.Echo<Task>(null), Is.Null);
        Assert.That(targetSource.Releases, Is.EqualTo(3));

        var work = new TaskCompletionSource<int>();
        Task<int> echoed = proxy.Echo(work.Task);
        Task<int> later = proxy.Later(work.Task);
        ValueTask<int> value = proxy.Echo(new ValueTask<int>(work.Task));
        Assert.That(targetSource.Releases, Is.EqualTo(3), "released while the method works");

        work.SetResult(42);

        Assert.That(await echoed, Is.EqualTo(42));
        Assert.That(await later, Is.EqualTo(42));
        Assert.That(await value, Is.EqualTo(42));
        Assert.That(targetSource.Releases, Is.EqualTo(6));
    }

    [Test]
    public async Task ReleasesTheTargetOfAVirtualMethodThatIsCalledOnTheClass()
    {
        var targetSource = new CountingTargetSource();
        var proxy = (Worker) CreateProxy(targetSource, ProxyKind.Decorator);
        var work = new TaskCompletionSource<int>();

        Task<int> call = proxy.Get(work.Task);
        Assert.That(targetSource.Releases, Is.Zero, "released while the method works");

        work.SetResult(42);

        Assert.That(await call, Is.EqualTo(42));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task ReleasesTheTargetWhenTheAdviceHasEnded([Values(ProxyKind.AdvisedComposition, ProxyKind.AdvisedDecorator)] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        var advice = new TaskCompletionSource<int>();
        IWorker proxy = CreateProxy(targetSource, kind, new LingeringInterceptor(advice.Task));

        Task call = proxy.Do(Task.FromResult(42));
        Assert.That(targetSource.Releases, Is.Zero, "released while the advice works");

        advice.SetResult(0);
        await call;

        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task ConsumesAValueTaskOnce([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();
        var source = new OneTimeSource(work.Task);

        ValueTask<int> call = proxy.Forward(new ValueTask<int>(source, 0));
        Assert.That(targetSource.Releases, Is.Zero, "released while the method works");

        work.SetResult(42);

        Assert.That(await call, Is.EqualTo(42));
        Assert.That(source.Results, Is.EqualTo(1));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public void ReleasesTheTargetWhenAValueTaskCannotBeRead(
        [Values] ProxyKind kind, [Values] bool pending, [Values] bool releaseFails)
    {
        var failure = new ApplicationException("can't release");
        var targetSource = new CountingTargetSource { ReleaseFailure = releaseFails ? failure : null };
        IWorker proxy = CreateProxy(targetSource, kind);
        var unreadable = new ValueTask<int>(new UsedUpSource(pending), 0);

        // a failure to release takes the place of that of the call, as for a synchronous method
        IResolveConstraint expected = releaseFails
            ? Throws.Exception.SameAs(failure)
            : Throws.InvalidOperationException.With.Message.EqualTo(pending ? "has a continuation" : "used up");
        Assert.That(() => { _ = proxy.Forward(unreadable); }, expected);
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task ReleasesTheTargetOnceAfterTheLastAttempt(
        [Values(ProxyKind.AdvisedComposition, ProxyKind.AdvisedDecorator)] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        var retry = new RetryAdvice(_ => { }) { RetryExpression = "on exception name InvalidOperationException retry 3x delay 1s" };
        retry.AfterPropertiesSet();
        IWorker proxy = CreateProxy(targetSource, kind, retry);
        TaskCompletionSource<int>[] attempts = [new(), new(), new()];

        Task<int> call = proxy.Next(new Queue<Task<int>>(attempts.Select(attempt => attempt.Task)));
        attempts[0].SetException(new InvalidOperationException("first"));
        attempts[1].SetException(new InvalidOperationException("second"));
        Assert.That(targetSource.Releases, Is.Zero, "released before the last attempt has ended");
        attempts[2].SetResult(42);

        Assert.That(await call, Is.EqualTo(42));
        Assert.That(targetSource.Gets, Is.EqualTo(1));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public async Task KeepsAllExceptionsOfTheWork([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();
        Exception[] failures = [new InvalidOperationException("first"), new ArgumentException("second")];

        Task[] calls =
        [
            proxy.Echo<Task>(work.Task),
            proxy.Echo(work.Task),
            proxy.Forward(new ValueTask<int>(work.Task)).AsTask()
        ];
        work.SetException(failures);

        foreach (Task call in calls)
        {
            await Assert.ThatAsync(() => call, Throws.Exception.SameAs(failures[0]));
            Assert.That(call.Exception.InnerExceptions, Is.EqualTo(failures));
        }

        Assert.That(targetSource.Releases, Is.EqualTo(3));
    }

    [Test]
    public async Task AFailureToReleaseIsInTheTask([Values] ProxyKind kind, [Values] Returns returns)
    {
        var failure = new ApplicationException("can't release");
        var targetSource = new CountingTargetSource { ReleaseFailure = failure };
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();

        Task call = Call(proxy, returns, work.Task);
        work.SetResult(42);

        await Assert.ThatAsync(() => call, Throws.Exception.SameAs(failure));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public void AFailureToReleaseAfterWorkThatHasEndedIsThrownByTheCall([Values] ProxyKind kind)
    {
        var failure = new ApplicationException("can't release");
        var targetSource = new CountingTargetSource { ReleaseFailure = failure };
        IWorker proxy = CreateProxy(targetSource, kind);

        Assert.That(() => { proxy.Do(Task.FromResult(42)); }, Throws.Exception.SameAs(failure));
        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    [Test]
    public void ABlockedCallerDoesNotStopTheRelease([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();

        SynchronizationContext previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new BlockedContext());
        try
        {
            Task<int> call = proxy.Get(work.Task);
            Task.Run(() => work.SetResult(42));

            Assert.That(call.Wait(s_patience), Is.True);
            Assert.That(targetSource.Releases, Is.EqualTo(1));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Test]
    public async Task LeavesTheTaskOfAStaticTargetSourceAlone([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource(isStatic: true);
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();

        Assert.That(proxy.Echo(work.Task), Is.SameAs(work.Task));
        Assert.That(targetSource.Releases, Is.EqualTo(1));

        work.SetResult(42);
        await work.Task;
    }

    [Test]
    public async Task DoesNotWaitForATaskThatTheMethodDoesNotDeclare([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);
        var work = new TaskCompletionSource<int>();

        Assert.That(proxy.Undeclared(work.Task), Is.SameAs(work.Task));
        Assert.That(targetSource.Releases, Is.EqualTo(1));

        work.SetResult(42);
        await work.Task;
    }

    [Test]
    public async Task DoesNotWaitForAnAsyncStream([Values] ProxyKind kind)
    {
        var targetSource = new CountingTargetSource();
        IWorker proxy = CreateProxy(targetSource, kind);

        IAsyncEnumerable<int> stream = proxy.Stream(Task.FromResult(42));

        // nobody may ever read the stream, so nothing later can be relied on to release the target
        Assert.That(targetSource.Releases, Is.EqualTo(1));
        await foreach (int item in stream)
        {
            Assert.That(item, Is.EqualTo(42));
        }

        Assert.That(targetSource.Releases, Is.EqualTo(1));
    }

    private static SimplePoolTargetSource CreatePool()
    {
        var objectFactory = new DefaultListableObjectFactory();
        objectFactory.RegisterObjectDefinition("worker", new RootObjectDefinition(typeof(Worker), false));

        var pool = new SimplePoolTargetSource { TargetObjectName = "worker", MaxSize = 1 };
        pool.ObjectFactory = objectFactory;
        return pool;
    }

    [Test]
    public async Task APoolKeepsTheObjectUntilTheWorkHasEnded([Values] ProxyKind kind, [Values] Returns returns)
    {
        using SimplePoolTargetSource pool = CreatePool();
        IWorker proxy = CreateProxy(pool, kind);
        var work = new TaskCompletionSource<int>();

        Task call = Call(proxy, returns, work.Task);

        // no other caller can get the object
        Assert.That(pool.Active, Is.EqualTo(1));
        Assert.That(pool.Free, Is.Zero);

        work.SetResult(42);
        await call;

        Assert.That(pool.Active, Is.Zero);
    }

    [Test]
    public async Task APoolOfOneServesOneAwaitAfterTheOther([Values] ProxyKind kind)
    {
        using SimplePoolTargetSource pool = CreatePool();
        IWorker proxy = CreateProxy(pool, kind);

        async Task Loop()
        {
            for (int i = 0; i < 100; i++)
            {
                var work = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<int> call = proxy.Get(work.Task);
                work.SetResult(i);

                Assert.That(await call.ConfigureAwait(false), Is.EqualTo(i));
                Assert.That(pool.Active, Is.Zero);
            }
        }

        // a pool that is empty blocks the thread that asks it
        Task loop = Task.Run(Loop);
        Assert.That(await Task.WhenAny(loop, Task.Delay(s_patience)), Is.SameAs(loop));
        await loop;
    }
}
