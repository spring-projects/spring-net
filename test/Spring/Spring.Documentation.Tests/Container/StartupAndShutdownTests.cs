using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;

namespace Shop.Startup;

#region startup-and-shutdown-class
public class ProductCache : IDisposable
{
    [PostConstruct]
    public void Load() => Console.WriteLine("loaded");

    public void Dispose() => Console.WriteLine("disposed");
}
#endregion

[Configuration]
public class CacheConfiguration
{
    [ObjectDef]
    public virtual ProductCache Cache() => new();
}

public class LegacyServer
{
    public void Open() => Console.WriteLine("opened");

    public void Close() => Console.WriteLine("closed");
}

[Configuration]
public class ServerConfiguration
{
    #region startup-and-shutdown-names
    [ObjectDef(InitMethod = "Open", DestroyMethod = "Close")]
    public virtual LegacyServer Server() => new LegacyServer();
    #endregion
}

public class Everything : IInitializingObject, IDisposable
{
    public Everything() => Console.WriteLine("constructor");

    public string Name
    {
        set => Console.WriteLine("properties");
    }

    [PostConstruct]
    public void Attribute() => Console.WriteLine("[PostConstruct]");

    public void AfterPropertiesSet() => Console.WriteLine("AfterPropertiesSet");

    public void Init() => Console.WriteLine("InitMethod");

    [PreDestroy]
    public void EndAttribute() => Console.WriteLine("[PreDestroy]");

    public void Dispose() => Console.WriteLine("Dispose");

    public void Destroy2() => Console.WriteLine("DestroyMethod");
}

[Configuration]
public class EverythingConfiguration
{
    [ObjectDef(InitMethod = "Init", DestroyMethod = "Destroy2")]
    public virtual Everything Everything() => new() { Name = "x" };
}

[Configuration]
public class MisspeltStart
{
    [ObjectDef(InitMethod = "Oepn")]
    public virtual LegacyServer Server() => new();
}

[Configuration]
public class MisspeltEnd
{
    [ObjectDef(DestroyMethod = "Colse")]
    public virtual LegacyServer Server() => new();
}

public class AsyncCache : IAsyncDisposable
{
    private readonly TaskCompletionSource<bool> _neverCompleted = new();

    public bool Loaded { get; private set; }

    [PostConstruct]
    public async Task Load()
    {
        await _neverCompleted.Task;
        Loaded = true;
    }

    [PostConstruct]
    public async Task Fail()
    {
        await Task.Yield();
        throw new InvalidOperationException("nobody sees this");
    }

    public ValueTask DisposeAsync()
    {
        Console.WriteLine("disposed");
        return default;
    }
}

[Configuration]
public class AsyncConfiguration
{
    [ObjectDef]
    public virtual AsyncCache Cache() => new();
}

public class Database : IDisposable
{
    public void Dispose() => Console.WriteLine("database disposed");
}

public class ByConstructor(Database database) : IDisposable
{
    public Database Database => database;

    public void Dispose() => Console.WriteLine("user disposed");
}

public class ByProperty : IDisposable
{
    public Database Database { get; set; }

    public void Dispose() => Console.WriteLine("user disposed");
}

public class FailsAtTheEnd : IDisposable
{
    public void Dispose() => throw new InvalidOperationException();
}

[Configuration]
public class FailingConfiguration
{
    [ObjectDef]
    public virtual ProductCache Cache() => new();

    [ObjectDef]
    public virtual FailsAtTheEnd Failing() => new();
}

public class FailsAtTheStart
{
    [PostConstruct]
    public void Load() => throw new InvalidOperationException("no connection");
}

[Configuration]
public class FailingStart
{
    [ObjectDef]
    public virtual ProductCache Cache() => new();

    [ObjectDef]
    public virtual FailsAtTheStart Failing() => new();
}

public class StartupAndShutdownTests
{
    [TestCase(typeof(CacheConfiguration), new[] { "loaded", "disposed" })]
    [TestCase(typeof(ServerConfiguration), new[] { "opened", "closed" })]
    [TestCase(typeof(EverythingConfiguration), new[]
    {
        "constructor", "properties", "[PostConstruct]", "AfterPropertiesSet", "InitMethod", "[PreDestroy]", "Dispose", "DestroyMethod"
    })]
    [TestCase(typeof(MisspeltEnd), new string[0])]
    [TestCase(typeof(AsyncConfiguration), new string[0])]
    [TestCase(typeof(FailingConfiguration), new[] { "loaded", "disposed" })]
    public void Code(Type configuration, string[] expected)
    {
        Assert.That(Output(() => Start(configuration).Dispose()), Is.EqualTo(expected));
    }

    [Test]
    public void AsyncMethodIsNotAwaited()
    {
        using var context = Start(typeof(AsyncConfiguration));

        Assert.That(context.GetObject<AsyncCache>().Loaded, Is.False);
    }

    [Test]
    public void MisspeltStartFails()
    {
        Assert.That(() => Start(typeof(MisspeltStart)), Throws.TypeOf<ObjectCreationException>());
    }

    [Test]
    public void FailedStartDisposesWhatExists()
    {
        var output = Output(() => Assert.That(() => Start(typeof(FailingStart)),
            Throws.TypeOf<ObjectCreationException>().With.Message.Contains("'Failing'")));

        Assert.That(output, Is.EqualTo(new[] { "loaded", "disposed" }));
    }

    [TestCase("startup-and-shutdown.xml", new[] { "loaded", "opened", "closed", "disposed" })]
    [TestCase("startup-and-shutdown-no-attributes.xml", new[] { "disposed" })]
    [TestCase("startup-and-shutdown-constructor.xml", new[] { "user disposed", "database disposed" })]
    [TestCase("startup-and-shutdown-property.xml", new[] { "database disposed", "user disposed" })]
    [TestCase("startup-and-shutdown-depends-on.xml", new[] { "user disposed", "database disposed" })]
    public void Xml(string file, string[] expected)
    {
        Assert.That(Output(() => new XmlApplicationContext("file://~/Container/" + file).Dispose()), Is.EqualTo(expected));
    }

    private static string[] Output(Action action) => Tests.ConsoleOutput.Of(action);

    private static CodeConfigApplicationContext Start(Type configuration)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == configuration);
        context.Refresh();
        return context;
    }
}
