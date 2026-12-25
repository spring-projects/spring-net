using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core;
using Spring.Objects.Factory;

namespace Shop.XmlConfiguration;

public class OrderFiles(string folder)
{
    public string Folder => folder;
}

public class OrderService(OrderFiles files)
{
    public OrderFiles Files => files;

    public int MaxLines { get; set; } = 10;
}

public class PaymentService;

public class Store<T>
{
    public class Entry;
}

public class XmlConfigurationTests
{
    [Test]
    public void File()
    {
        using var context = new XmlApplicationContext("file://~/Container/xml-configuration.xml");

        var orders = context.GetObject<OrderService>("orderService");
        Assert.That(orders.Files.Folder, Is.EqualTo("orders"));
        Assert.That(orders.MaxLines, Is.EqualTo(50));
        Assert.That(context.GetObject("orders"), Is.SameAs(orders));
        Assert.That(context.GetObject("sales"), Is.SameAs(orders));
        Assert.That(context.GetObject<PaymentService>(), Is.Not.Null);
    }

    [Test]
    public void LaterFileWins()
    {
        #region xml-configuration-files
        using var context = new XmlApplicationContext(
            "file://~/Container/xml-configuration.xml",
            "file://~/Container/xml-configuration-test.xml");
        #endregion

        Assert.That(context.GetObject<OrderFiles>().Folder, Is.EqualTo("test-orders"));
        Assert.That(context.GetObject<OrderService>("orderService").Files.Folder, Is.EqualTo("test-orders"));
    }

    [Test]
    public void TypeNames()
    {
        using var context = new XmlApplicationContext("file://~/Container/xml-configuration-types.xml");

        Assert.That(context.GetObject("own"), Is.InstanceOf<Store<PaymentService>>());
        Assert.That(context.GetObject("list"), Is.InstanceOf<List<string>>());
        Assert.That(context.GetObject("mscorlib"), Is.InstanceOf<List<string>>());
        Assert.That(context.GetObject("brackets"), Is.InstanceOf<List<PaymentService>>());
        Assert.That(context.GetObject("nested"), Is.InstanceOf<Outer.Inner>());
        Assert.That(context.GetObject("short"), Is.InstanceOf<PaymentService>());
    }

    [Test]
    public void NoNameGivesTheTypeName()
    {
        using var context = new XmlApplicationContext("file://~/Container/xml-configuration-types.xml");

        Assert.That(context.ContainsObject("Shop.XmlConfiguration.PaymentService#0"), Is.True);
    }

    [TestCase("schema", typeof(ObjectDefinitionStoreException), "'typ' attribute is not declared")]
    [TestCase("type", typeof(CannotLoadObjectTypeException), "Cannot resolve type [Shop.XmlConfiguration.OrderSrevice, Shop]")]
    [TestCase("property", typeof(ObjectCreationException), "'MaxLine' node cannot be resolved")]
    public void Mistakes(string name, Type exception, string message)
    {
        Assert.That(() => new XmlApplicationContext($"file://~/Container/xml-configuration-mistake-{name}.xml"),
            Throws.TypeOf(exception).With.Message.Contains(message).And.Message.Contains("line 3").IgnoreCase);
    }

    [Test]
    public void MistakeInALazyObjectShowsLater()
    {
        using var context = new XmlApplicationContext("file://~/Container/xml-configuration-mistake-lazy.xml");

        Assert.That(() => context.GetObject("orders"), Throws.TypeOf<CannotLoadObjectTypeException>());
    }

    [Test]
    public void MissingFile()
    {
        Assert.That(() => new XmlApplicationContext("file://~/Container/missing.xml"),
            Throws.TypeOf<ObjectDefinitionStoreException>().With.Message.Contains("IOException parsing XML document from file [")
                .And.InnerException.TypeOf<FileNotFoundException>());
    }

    [Test]
    public void PathWithoutTheProgramFolder()
    {
        var original = Environment.CurrentDirectory;
        Environment.CurrentDirectory = Path.Combine(AppContext.BaseDirectory, "Container");
        try
        {
            using var context = new XmlApplicationContext("file://xml-configuration-test.xml");

            Assert.That(context.GetObject<OrderFiles>().Folder, Is.EqualTo("test-orders"));
        }
        finally
        {
            Environment.CurrentDirectory = original;
        }
    }
}

public class Outer
{
    public class Inner;
}
