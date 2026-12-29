using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spring.Objects.Factory.Xml;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// The methods that &lt;lookup-method&gt; and &lt;replaced-method&gt; leave as they are, and what the log says about them.
/// A replacer works with objects, which can't stand for a variable and, on modern .NET, for a ref struct.
/// </summary>
[TestFixture]
public class MethodInjectionLimitsTests
{
    public ref struct Token
    {
        public int Value;
    }

    public class Gauge
    {
        private int _level = 1;

        public virtual ref int Level() => ref _level;
        public virtual ref int First<T>() => ref _level;
        public virtual int Read(Token token) => -1;
        public virtual int Reset(ref Token token) => -1;
        public virtual Token Make() => new() { Value = 3 };
#if NET
        public virtual int Length<T>(ReadOnlySpan<char> text) => text.Length;
#endif
    }

    public class Meter
    {
        private int _level = 1;

        public virtual ref int Level() => ref _level;
        public virtual Token Make() => new() { Value = 3 };
    }

    public unsafe class Probe
    {
        public virtual int Read<T>(int* value) => *value;
        public virtual int Peek<T>(ref int* value) => *value;
        public virtual int* Locate<T>() => null;
        public virtual int Write(int* value) => *value;
    }

    public abstract class Dial
    {
        public abstract ref int Level();
    }

    public class Press
    {
        public virtual string Create() => "own";
        public virtual string Create<T>() => "own";
    }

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
    public void AMethodThatReturnsByReferenceRunsItsOwnCodeAndIsLoggedOnce()
    {
        var (factory, replacer) = Register<Gauge>(Replaced("Level"), Replaced("First"));

        Gauge first = (Gauge) factory.GetObject("target");
        Gauge second = (Gauge) factory.GetObject("target");

        Assert.That(new[] { first.Level(), first.First<string>(), second.Level() }, Is.All.EqualTo(1));
        Assert.That(replacer.Method, Is.Null);
        Assert.That(Messages(LogLevel.Warning), Has.Count.EqualTo(2));
        AssertWarns("Level()", "it returns by reference");
        AssertWarns("First[T]()", "it returns by reference");
    }

    [Test]
    public void AMethodWithARefStructRunsItsOwnCodeWhereAReplacerCannotServeIt()
    {
        var (factory, replacer) = Register<Gauge>(Replaced("Read", "Token"), Replaced("Reset", "Token"), Replaced("Make"));
        Gauge gauge = (Gauge) factory.GetObject("target");
        Token token = default;

#if NET
        Assert.That(new[] { gauge.Read(token), gauge.Reset(ref token), gauge.Make().Value }, Is.EqualTo(new[] { -1, -1, 3 }));
        Assert.That(replacer.Method, Is.Null);
        Assert.That(Messages(LogLevel.Warning), Has.Count.EqualTo(3));
        AssertWarns("Read(", "it has a ref struct parameter");
        AssertWarns("Reset(", "it has a ref struct parameter");
        AssertWarns("Make()", "it returns a ref struct");
#else
        // .NET Framework boxes a ref struct like any other struct
        replacer.Result = 5;
        Assert.That(new[] { gauge.Read(token), gauge.Reset(ref token) }, Is.All.EqualTo(5));
        replacer.Result = Activator.CreateInstance(typeof(Token));
        Assert.That(gauge.Make().Value, Is.Zero);
        Assert.That(Messages(LogLevel.Warning), Is.Empty);
#endif
    }

#if NET
    [Test]
    public void AGenericMethodWithARefStructRunsItsOwnCode()
    {
        var (factory, replacer) = Register<Gauge>(Replaced("Length", "ReadOnlySpan"));
        Gauge gauge = (Gauge) factory.GetObject("target");

        Assert.That(gauge.Length<string>("four"), Is.EqualTo(4));
        Assert.That(replacer.Method, Is.Null);
        AssertWarns("Length[T](", "it has a ref struct parameter");
    }
#endif

    // a pointer can't be boxed; the replacer of a method that isn't generic ignores the argument, as before
    [Test]
    public unsafe void AGenericMethodWithAPointerParameterRunsItsOwnCode()
    {
        var (factory, replacer) = Register<Probe>(Replaced("Read", "Int32"), Replaced("Write", "Int32"));
        Probe probe = (Probe) factory.GetObject("target");
        int value = 7;

        Assert.That(probe.Read<string>(&value), Is.EqualTo(7));
        Assert.That(replacer.Method, Is.Null);
        AssertWarns("Read[T](", "it has a pointer parameter");

        replacer.Result = 5;
        Assert.That(probe.Write(&value), Is.EqualTo(5));
    }

    [Test]
    public unsafe void AGenericMethodWithAPointerByReferenceRunsItsOwnCode()
    {
        var (factory, replacer) = Register<Probe>(Replaced("Peek", "Int32"));
        Probe probe = (Probe) factory.GetObject("target");
        int value = 7;
        int* pointer = &value;

        Assert.That(probe.Peek<string>(ref pointer), Is.EqualTo(7));
        Assert.That(replacer.Method, Is.Null);
        AssertWarns("Peek[T](", "it has a pointer parameter");
    }

    [Test]
    public unsafe void AGenericMethodThatReturnsAPointerRunsItsOwnCode()
    {
        var (factory, replacer) = Register<Probe>(Replaced("Locate"));
        Probe probe = (Probe) factory.GetObject("target");

        Assert.That(probe.Locate<string>() == null, Is.True);
        Assert.That(replacer.Method, Is.Null);
        AssertWarns("Locate[T](", "it returns a pointer");
    }

    [Test]
    public void ALookupMethodThatNoObjectCanServeRunsItsOwnCode()
    {
        var (factory, _) = Register<Meter>(new LookupMethodOverride("Level", "level"), new LookupMethodOverride("Make", "token"));
        factory.RegisterSingleton("level", 5);
#if NET
        factory.RegisterSingleton("token", "no token");
#else
        factory.RegisterSingleton("token", Activator.CreateInstance(typeof(Token)));
#endif

        Meter meter = (Meter) factory.GetObject("target");

        Assert.That(meter.Level(), Is.EqualTo(1));
        AssertWarns("Level()", "it returns by reference");
#if NET
        Assert.That(meter.Make().Value, Is.EqualTo(3));
        AssertWarns("Make()", "it returns a ref struct");
#else
        Assert.That(meter.Make().Value, Is.Zero);
        Assert.That(Messages(LogLevel.Warning), Has.Count.EqualTo(1));
#endif
    }

    // there is no code of its own to run
    [Test]
    public void AnAbstractLookupMethodThatNoObjectCanServeKeepsFailing()
    {
        var (factory, _) = Register<Dial>(new LookupMethodOverride("Level", "level"));
        factory.RegisterSingleton("level", 5);

        Assert.That(() => { ((Dial) factory.GetObject("target")).Level(); }, Throws.Exception);
        Assert.That(Messages(LogLevel.Warning), Is.Empty);
    }

    [Test]
    public void AGenericMethodLeftForTheOneThatIsNotGenericIsLogged()
    {
        var (factory, _) = Register<Press>(Replaced("Create"));

        factory.GetObject("target");

        Assert.That(Messages(LogLevel.Information), Has.Exactly(1).Contains("Create[T]()"));
        Assert.That(Messages(LogLevel.Warning), Is.Empty);
    }

    private static ReplacedMethodOverride Replaced(string name, params string[] argumentTypes)
    {
        ReplacedMethodOverride replaced = new(name, "replacer");
        foreach (string argumentType in argumentTypes)
        {
            replaced.AddTypeIdentifier(argumentType);
        }

        return replaced;
    }

    // a prototype, so that a test can create it twice from one generated class
    private static (DefaultListableObjectFactory, GenericMethodInjectionTests.Recorder) Register<T>(params MethodOverride[] overrides)
    {
        DefaultListableObjectFactory factory = new();
        RootObjectDefinition definition = new(typeof(T)) { IsSingleton = false };
        foreach (MethodOverride methodOverride in overrides)
        {
            definition.MethodOverrides.Add(methodOverride);
        }

        GenericMethodInjectionTests.Recorder replacer = new();
        factory.RegisterObjectDefinition("target", definition);
        factory.RegisterSingleton("replacer", replacer);
        return (factory, replacer);
    }

    private void AssertWarns(string method, string reason)
    {
        Assert.That(Messages(LogLevel.Warning), Has.Some.Contains(method).And.Contains(reason));
    }

    private List<string> Messages(LogLevel level)
    {
        return _log.Messages.Where(m => m.Level == level).Select(m => m.Text).ToList();
    }

    private sealed class RecordingLoggerFactory : ILoggerFactory, ILogger
    {
        public List<(LogLevel Level, string Text)> Messages { get; } = [];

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
            Messages.Add((logLevel, formatter(state, exception)));
        }
    }
}
