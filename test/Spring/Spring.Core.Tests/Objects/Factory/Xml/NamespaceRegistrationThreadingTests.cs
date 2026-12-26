using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spring.Context.Config;
using Spring.Core.IO;
using Spring.Objects.Factory.Support;

namespace Spring.Objects.Factory.Xml;

/// <summary>
/// A file is read while another thread is still registering the parser of a namespace it uses.
/// </summary>
[TestFixture]
public sealed class NamespaceRegistrationThreadingTests
{
    private const string ContextNamespace = "http://www.springframework.net/context";

    private const string FileThatUsesTheContextNamespace =
        "<objects xmlns='http://www.springframework.net' xmlns:context='" + ContextNamespace + "'><context:attribute-config/></objects>";

    [SetUp]
    public void ForgetTheParsers()
    {
        NamespaceParserRegistry.Reset();
    }

    [TearDown]
    public void ForgetTheHeldParser()
    {
        NamespaceParserRegistry.Reset();
    }

    [Test]
    public void AReaderWaitsForTheSchemaOfAParserThatIsBeingRegistered()
    {
        ResourceHandlerRegistry.RegisterResourceHandler(HeldSchemaResource.Scheme, typeof(HeldSchemaResource));
        using var loading = HeldSchemaResource.Loading = new ManualResetEventSlim();
        using var release = HeldSchemaResource.Release = new ManualResetEventSlim();

        var registration = new Thread(() => NamespaceParserRegistry.RegisterParser(
            new ContextNamespaceParser(), ContextNamespace, HeldSchemaResource.Scheme + "://context"));
        registration.Start();
        Assert.That(loading.Wait(TimeSpan.FromSeconds(30)), Is.True, "the schema was never loaded");

        var reading = Task.Run(() => new XmlObjectDefinitionReader(new DefaultListableObjectFactory())
            .LoadObjectDefinitions(new StringResource(FileThatUsesTheContextNamespace)));

        // time for the reader to reach the namespace: it can only finish now if it does not wait for the registration
        Task.WaitAny([reading], TimeSpan.FromSeconds(3));
        release.Set();

        Assert.That(registration.Join(TimeSpan.FromSeconds(30)), Is.True, "the registration never ended");
        Assert.That(Task.WaitAny([reading], TimeSpan.FromSeconds(30)), Is.Zero, "the file is still being read");
        Assert.That(() => reading.GetAwaiter().GetResult(), Throws.Nothing);
    }

    // another thread can register a parser after a reader has taken its own copy of the schemas
    [Test]
    public void AReaderReadsTheFileAgainWhenTheSchemaCameAfterItStarted()
    {
        var originalFactory = LogManager.LoggerFactory;
        using var log = new OnReaderCreated(() => NamespaceParserRegistry.RegisterParser(new ContextNamespaceParser()));
        LogManager.LoggerFactory = log;
        try
        {
            var reader = new XmlObjectDefinitionReader(new DefaultListableObjectFactory());

            Assert.That(() => reader.LoadObjectDefinitions(new StringResource(FileThatUsesTheContextNamespace)), Throws.Nothing);
            Assert.That(log.Ran, Is.True, "the parser was never registered");
        }
        finally
        {
            LogManager.LoggerFactory = originalFactory;
        }
    }

    /// <summary>
    /// Runs an action once, when the reader logs which XML reader it has created.
    /// </summary>
    private sealed class OnReaderCreated(Action action) : ILoggerFactory, ILogger
    {
        public bool Ran { get; private set; }

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullLogger.Instance.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (!Ran && formatter(state, exception).StartsWith("Using the following XmlReader", StringComparison.Ordinal))
            {
                Ran = true;
                action();
            }
        }
    }

    /// <summary>
    /// The schema of the context namespace, which is only handed out when the test says so.
    /// </summary>
    private sealed class HeldSchemaResource : AbstractResource
    {
        public const string Scheme = "held-schema";

        public static ManualResetEventSlim Loading;

        public static ManualResetEventSlim Release;

        private readonly IResource _schema = new ConfigurableResourceLoader().GetResource(
            NamespaceParserRegistry.GetAssemblySchemaLocation(
                typeof(ContextNamespaceParser), "/Spring.Context.Config/spring-context-2.0.xsd"));

        public HeldSchemaResource(string uri)
        {
        }

        public override Stream InputStream
        {
            get
            {
                Loading.Set();
                Release.Wait(TimeSpan.FromSeconds(60));
                return _schema.InputStream;
            }
        }

        public override Uri Uri => _schema.Uri;

        public override string Description => Scheme + " " + _schema.Description;
    }
}
