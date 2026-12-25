using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context.Support;

namespace Shop.Tests;

public class LoggingTests
{
    [TearDown]
    public void StopLogging() => Spring.LogManager.LoggerFactory = null;

    [Test]
    public void LogsToTheConsole()
    {
        Assert.That(() =>
        {
            #region logging-setup
            using var loggers = LoggerFactory.Create(logging => logging
                .AddConsole()
                .AddFilter("Spring", LogLevel.Information));

            // Before the first container: the loggers it has made already stay as they are.
            Spring.LogManager.LoggerFactory = loggers;
            #endregion

            using var context = new XmlApplicationContext("file://objects.xml");
        }, Throws.Nothing);
    }

    [Test]
    public void ContainerAsksTheFactoryForItsLoggers()
    {
        var log = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(log));
        Spring.LogManager.LoggerFactory = factory;

        using var context = new XmlApplicationContext("file://objects.xml");

        Assert.That(log.Categories, Has.Some.StartsWith("Spring."));
        Assert.That(log.Entries, Is.Not.Empty);
    }
}
