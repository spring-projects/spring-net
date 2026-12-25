using System.Collections.Specialized;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spring.Objects.Factory.Support;

namespace Spring.Objects.Factory.Config;

/// <summary>
/// The values that go into object definitions can be secrets, so they must stay out of the debug log.
/// </summary>
[TestFixture]
public sealed class ConfigurerLoggingTests
{
    private const string Secret = "Server=db;Password=s3cret";

    private ILoggerFactory _originalFactory;
    private RecordingLoggerFactory _log;

    [SetUp]
    public void StartRecording()
    {
        _originalFactory = LogManager.LoggerFactory;
        _log = new RecordingLoggerFactory();
        LogManager.LoggerFactory = _log;
    }

    [TearDown]
    public void StopRecording()
    {
        LogManager.LoggerFactory = _originalFactory;
        _log.Dispose();
    }

    [Test]
    public void VariablePlaceholderConfigurerLogsTheNameOfAPlaceholderOnly()
    {
        var factory = FactoryWithName("${connection}");
        var source = new DictionaryVariableSource().Add("connection", Secret);

        new VariablePlaceholderConfigurer(source).PostProcessObjectFactory(factory);

        AssertSecretIsSetAndNotLogged(factory, "Resolving placeholder 'connection'.");
    }

    [Test]
    public void PropertyPlaceholderConfigurerLogsTheNameOfAPlaceholderOnly()
    {
        var factory = FactoryWithName("${connection}");
        var configurer = new PropertyPlaceholderConfigurer
        {
            Properties = new NameValueCollection { ["connection"] = Secret }
        };

        configurer.PostProcessObjectFactory(factory);

        AssertSecretIsSetAndNotLogged(factory, "Resolving placeholder 'connection'.");
    }

    [Test]
    public void PropertyOverrideConfigurerLogsTheNameOfAPropertyOnly()
    {
        var factory = FactoryWithName("none");
        var configurer = new PropertyOverrideConfigurer
        {
            Properties = new NameValueCollection { ["target.name"] = Secret }
        };

        configurer.PostProcessObjectFactory(factory);

        AssertSecretIsSetAndNotLogged(factory, "Overriding property 'target.name'.");
    }

    [Test]
    public void PropertiesObjectDefinitionReaderLogsTheNamesOfThePropertiesOnly()
    {
        var factory = new DefaultListableObjectFactory();
        var definitions = new Dictionary<string, string>
        {
            ["target.class"] = typeof(TestObject).AssemblyQualifiedName,
            ["target.name"] = Secret
        };

        new PropertiesObjectDefinitionReader(factory).RegisterObjectDefinitions(definitions);

        Assert.That(((TestObject) factory.GetObject("target")).Name, Is.EqualTo(Secret));
        Assert.That(_log.Messages, Has.Some.EqualTo("Properties of object 'target': name"));
        Assert.That(_log.Messages, Has.None.Contains("s3cret"));
    }

    private static DefaultListableObjectFactory FactoryWithName(string name)
    {
        var values = new MutablePropertyValues();
        values.Add("name", name);

        var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("target", new RootObjectDefinition(typeof(TestObject), values));
        return factory;
    }

    private void AssertSecretIsSetAndNotLogged(DefaultListableObjectFactory factory, string expectedMessage)
    {
        Assert.That(((TestObject) factory.GetObject("target")).Name, Is.EqualTo(Secret));
        Assert.That(_log.Messages, Has.Some.EqualTo(expectedMessage));
        Assert.That(_log.Messages, Has.None.Contains("s3cret"));
    }

    private sealed class RecordingLoggerFactory : ILoggerFactory, ILogger
    {
        public List<string> Messages { get; } = [];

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
            Messages.Add(formatter(state, exception));
        }
    }
}
