using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

/// <summary>
/// Records the warnings and errors of the whole test assembly. It is outside of any namespace, because the
/// loggers of the containers are created once, so the factory has to be set before the first test.
/// </summary>
[SetUpFixture]
public class RecordedLogs : ILoggerFactory, ILogger
{
    private static readonly ConcurrentQueue<(LogLevel Level, string Message, Exception Exception)> s_entries = new();

    private ILoggerFactory _originalFactory;

    /// <summary>
    /// The warnings and errors logged so far.
    /// </summary>
    public static IEnumerable<(LogLevel Level, string Message, Exception Exception)> Entries => s_entries;

    [OneTimeSetUp]
    public void Record()
    {
        _originalFactory = Spring.LogManager.LoggerFactory;
        Spring.LogManager.LoggerFactory = this;
    }

    [OneTimeTearDown]
    public void Restore() => Spring.LogManager.LoggerFactory = _originalFactory;

    ILogger ILoggerFactory.CreateLogger(string categoryName) => this;

    void ILoggerFactory.AddProvider(ILoggerProvider provider)
    {
    }

    void IDisposable.Dispose()
    {
    }

    IDisposable ILogger.BeginScope<TState>(TState state) => null;

    bool ILogger.IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    void ILogger.Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
    {
        if (logLevel >= LogLevel.Warning)
        {
            s_entries.Enqueue((logLevel, formatter(state, exception), exception));
        }
    }
}
