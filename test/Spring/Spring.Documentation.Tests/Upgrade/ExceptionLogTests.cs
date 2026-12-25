using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context.Support;

namespace Shop.Upgrade
{
    public interface IArchive
    {
        void Save(string order);
    }

    public class FullArchive : IArchive
    {
        public void Save(string order) => throw new IOException("disk full");
    }
}

namespace Shop.Tests
{
    using Shop.Upgrade;

    public class ExceptionLogTests
    {
        [TearDown]
        public void StopLogging() => Spring.LogManager.LoggerFactory = null;

        [Test]
        public void LogsTheMessageExpression()
        {
            var log = new RecordingLoggerProvider();
            using var factory = LoggerFactory.Create(logging => logging.AddProvider(log));
            Spring.LogManager.LoggerFactory = factory;
            using var context = new XmlApplicationContext("file://Upgrade/exception-log.xml");

            Assert.That(() => context.GetObject<IArchive>("archive").Save("order 1"), Throws.TypeOf<IOException>());

            Assert.That(log.Entries, Has.Some.EqualTo((LogLevel.Critical, "Could not save order 1: disk full")));
        }
    }
}
