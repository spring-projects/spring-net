using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;

namespace Shop.Factories;

public class Connection(string address) : IDisposable
{
    public string Address => address;

    public void Dispose() => Console.WriteLine("disposed");
}

#region factories-classes
public static class Connections
{
    public static Connection Open(string address) => new Connection(address);
}

public class ConnectionPool
{
    public Connection Take() => new Connection("pool");
}
#endregion

#region factories-factory-object
public class ConnectionFactory : IFactoryObject
{
    public string Address { get; set; }

    public object GetObject() => new Connection(Address);
    public Type ObjectType => typeof(Connection);
    public bool IsSingleton => true;
}
#endregion

[Configuration]
public class ConnectionConfiguration
{
    #region factories-code
    [ObjectDef]
    public virtual Connection Orders() => Connections.Open("orders");
    #endregion
}

#region factories-code-factory-object
[Configuration]
public class FactoryConfiguration
{
    [ObjectDef]
    public virtual ConnectionFactory Archive()
        => new ConnectionFactory { Address = "archive" };

    // What the factory makes. Do not call Archive().
    [Autowired]
    public Connection ArchiveConnection { get; set; }

    [ObjectDef]
    public virtual Report Report() => new Report(ArchiveConnection);
}
#endregion

[Configuration]
public class CallsTheFactoryMethod
{
    [ObjectDef]
    public virtual ConnectionFactory Archive() => new() { Address = "archive" };

    [ObjectDef]
    public virtual List<object> Results()
    {
        object result = Archive();
        return [result];
    }
}

public class Report(Connection connection)
{
    public Connection Connection => connection;
}

public class Discounts(decimal percent)
{
    public decimal Reduce(decimal price) => price - price * percent / 100;
}

public class PriceTag(Func<decimal, decimal> reduce)
{
    public decimal PriceOf(decimal price) => reduce(price);
}

public class FactoriesTests
{
    [Test]
    public void Code()
    {
        using var context = Start(typeof(ConnectionConfiguration));

        Assert.That(context.GetObject<Connection>().Address, Is.EqualTo("orders"));
    }

    [Test]
    public void FactoryObjectInCode()
    {
        using var context = Start(typeof(FactoryConfiguration));

        Assert.That(context.GetObject<Report>().Connection, Is.SameAs(context.GetObject("Archive")));
        Assert.That(context.GetObject<Connection>().Address, Is.EqualTo("archive"));
    }

    [Test]
    public void CallOfAFactoryObjectMethodGivesTheProduct()
    {
        using var context = Start(typeof(CallsTheFactoryMethod));

        // The method returns ConnectionFactory, and the call gives a Connection.
        Assert.That(context.GetObject<List<object>>()[0], Is.InstanceOf<Connection>());
    }

    [Test]
    public void Xml()
    {
        var output = Tests.ConsoleOutput.Of(() =>
        {
            using var context = new XmlApplicationContext("file://~/Container/factories.xml");

            Assert.That(context.GetObject<Connection>("orders").Address, Is.EqualTo("orders"));
            Assert.That(context.GetObject<Connection>("reports").Address, Is.EqualTo("pool"));
        });

        Assert.That(output, Is.EqualTo(new[] { "disposed", "disposed" }));
    }

    [Test]
    public void FactoryObjectInXml()
    {
        var output = Tests.ConsoleOutput.Of(() =>
        {
            using var context = new XmlApplicationContext("file://~/Container/factories-factory-object.xml");

            var archive = context.GetObject<Connection>("archive");
            Assert.That(archive.Address, Is.EqualTo("archive"));
            Assert.That(context.GetObject("archive"), Is.SameAs(archive));
            Assert.That(context.GetObject("&archive"), Is.InstanceOf<ConnectionFactory>());
        });

        Assert.That(output, Is.Empty); // the connection is not disposed
    }

    [Test]
    public void DelegateFromAMethod()
    {
        using var context = new XmlApplicationContext("file://~/Container/factories-delegate.xml");

        Assert.That(context.GetObject<PriceTag>().PriceOf(50), Is.EqualTo(45));
    }

    [Test]
    public void MisspeltMethod()
    {
        Assert.That(() => new XmlApplicationContext("file://~/Container/factories-mistake.xml"),
            Throws.TypeOf<ObjectCreationException>().With.Message.Contains("Cannot find matching factory method 'Opne"));
    }

    private static CodeConfigApplicationContext Start(Type configuration)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == configuration);
        context.Refresh();
        return context;
    }
}
