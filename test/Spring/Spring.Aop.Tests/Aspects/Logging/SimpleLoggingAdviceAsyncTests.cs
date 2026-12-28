using System.Reflection;
using AopAlliance.Intercept;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Aop.Framework;

namespace Spring.Aspects.Logging;

/// <summary>
/// For a method that returns a task, <see cref="SimpleLoggingAdvice"/> logs the end of the work, its duration and its
/// failure.
/// </summary>
[TestFixture]
public class SimpleLoggingAdviceAsyncTests
{
    public interface IService
    {
        Task Do();
        Task<int> Get();
        ValueTask DoValue();
        ValueTask<int> GetValue();
    }

    public class Service(Func<Task<int>> work) : IService
    {
        public Task Do() => work();
        public Task<int> Get() => work();
        public ValueTask DoValue() => new(work());
        public ValueTask<int> GetValue() => new(work());
    }

    public enum Returns
    {
        Task,
        TaskOfInt,
        ValueTask,
        ValueTaskOfInt
    }

    private static Task Call(IService service, Returns returns) => returns switch
    {
        Returns.Task => service.Do(),
        Returns.TaskOfInt => service.Get(),
        Returns.ValueTask => service.DoValue().AsTask(),
        _ => service.GetValue().AsTask()
    };

    private static string NameOf(Returns returns) => returns switch
    {
        Returns.Task => nameof(IService.Do),
        Returns.TaskOfInt => nameof(IService.Get),
        Returns.ValueTask => nameof(IService.DoValue),
        _ => nameof(IService.GetValue)
    };

    private static bool HasResult(Returns returns) => returns is Returns.TaskOfInt or Returns.ValueTaskOfInt;

    private readonly RecordingLogger _log = new();

    private IService Logged(Func<Task<int>> work, SimpleLoggingAdvice advice = null)
    {
        var factory = new ProxyFactory(new Service(work));
        factory.AddAdvice(advice ?? new SimpleLoggingAdvice(_log) { LogReturnValue = true, LogExecutionTime = true });
        return (IService) factory.GetProxy();
    }

    [SetUp]
    public void SetUp() => _log.Entries.Clear();

    [Test]
    public async Task TheExitIsLoggedWhenTheWorkHasEnded([Values] Returns returns)
    {
        var release = new TaskCompletionSource<int>();
        Task task = Call(Logged(() => release.Task), returns);
        Assert.That(_log.Messages, Is.EqualTo(new[] { "Entering " + NameOf(returns) }));

        await Task.Delay(100);
        release.SetResult(42);
        await task;

        Assert.That(_log.Messages, Has.Count.EqualTo(2));
        string exit = _log.Messages[1];
        Assert.That(exit, Does.Match("^Exiting " + NameOf(returns) + (HasResult(returns) ? ", return=42" : "") + @", [\d.,]+ ms$"));
        Assert.That(Milliseconds(exit), Is.GreaterThan(80));
    }

    [Test]
    public async Task ACompletedTaskIsHandedOnAndLoggedAtOnce([Values] Returns returns)
    {
        Task<int> done = Task.FromResult(42);
        IService service = Logged(() => done);

        Task task = Call(service, returns);

        Assert.That(_log.Messages, Has.Count.EqualTo(2));
        Assert.That(_log.Messages[1], Does.StartWith("Exiting " + NameOf(returns)));
        if (returns is Returns.Task or Returns.TaskOfInt)
        {
            Assert.That(task, Is.SameAs(done));
        }

        await task;
    }

    [Test]
    public async Task AFailureIsLoggedAsAnException([Values] Returns returns, [Values] bool afterAnAwait)
    {
        var failure = new TimeoutException();
        var release = new TaskCompletionSource<int>();
        if (!afterAnAwait)
        {
            release.SetException(failure);
        }

        Task task = Call(Logged(() => release.Task), returns);
        release.TrySetException(failure);

        await Assert.ThatAsync(() => task, Throws.Exception.SameAs(failure));
        Assert.That(_log.Messages, Has.Count.EqualTo(2));
        Assert.That(_log.Messages[1], Does.StartWith("Exception thrown in " + NameOf(returns)));
        Assert.That(_log.Entries[1].Exception, Is.SameAs(failure));
    }

    [Test]
    public async Task ACancellationIsLoggedAsAnException([Values] Returns returns)
    {
        var release = new TaskCompletionSource<int>();
        Task task = Call(Logged(() => release.Task), returns);
        release.SetCanceled();

        await Assert.ThatAsync(() => task, Throws.InstanceOf<OperationCanceledException>());

        Assert.That(task.Status, Is.EqualTo(TaskStatus.Canceled));
        Assert.That(_log.Entries[1].Exception, Is.InstanceOf<OperationCanceledException>());
        Assert.That(_log.Messages[1], Does.StartWith("Exception thrown in "));
    }

    [Test]
    public void AnExceptionBeforeTheTaskIsLoggedAndThrownByTheCall([Values] Returns returns)
    {
        var failure = new TimeoutException();
        IService service = Logged(() => throw failure);

        Assert.That(() => { Call(service, returns); }, Throws.Exception.SameAs(failure));
        Assert.That(_log.Entries[1].Exception, Is.SameAs(failure));
    }

    [Test]
    public async Task AnOverriddenExitMessageGetsTheResultOnce([Values(Returns.TaskOfInt, Returns.ValueTaskOfInt)] Returns returns)
    {
        var advice = new ExitSpy(_log);
        var release = new TaskCompletionSource<int>();
        Task task = Call(Logged(() => release.Task, advice), returns);
        Assert.That(advice.Results, Is.Empty);

        release.SetResult(42);
        await task;

        Assert.That(advice.Results, Is.EqualTo(new object[] { 42 }));
    }

    [Test]
    public async Task NothingIsWaitedForWhenTheLevelIsOff([Values] Returns returns)
    {
        _log.Enabled = false;
        try
        {
            var release = new TaskCompletionSource<int>();
            IService service = Logged(() => release.Task);

            if (returns == Returns.TaskOfInt)
            {
                Assert.That(service.Get(), Is.SameAs(release.Task));
            }

            Task task = Call(service, returns);
            release.SetResult(42);
            await task;

            Assert.That(_log.Entries, Is.Empty);
        }
        finally
        {
            _log.Enabled = true;
        }
    }

    private static double Milliseconds(string message)
    {
        return double.Parse(message.Substring(message.LastIndexOf(", ") + 2).Replace(" ms", ""));
    }

    private sealed class ExitSpy(ILogger log) : SimpleLoggingAdvice(log)
    {
        public List<object> Results { get; } = [];

        protected override string GetExitMessage(IMethodInvocation invocation, object returnValue, TimeSpan executionTimeSpan, string idString)
        {
            Results.Add(returnValue);
            return "exit";
        }
    }

    private sealed class RecordingLogger : ILogger
    {
        public bool Enabled { get; set; } = true;

        public List<(string Message, Exception Exception)> Entries { get; } = [];

        public List<string> Messages => Entries.Select(x => x.Message).ToList();

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            lock (Entries)
            {
                Entries.Add((formatter(state, exception), exception));
            }
        }

        public bool IsEnabled(LogLevel logLevel) => Enabled;

        public IDisposable BeginScope<TState>(TState state) => null;
    }
}
