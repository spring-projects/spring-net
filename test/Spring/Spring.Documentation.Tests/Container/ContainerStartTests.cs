using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;

namespace Shop.Starting;

[Configuration]
public class TwoRepositories
{
    [ObjectDef]
    public virtual IOrderRepository Open() => new InMemoryOrderRepository();

    [ObjectDef]
    public virtual IOrderRepository Archive() => new InMemoryOrderRepository();
}

public class ContainerStartTests
{
    [Test]
    public void Code()
    {
        #region container-code
        using var context = new CodeConfigApplicationContext();
        context.Register<ShopConfiguration>();
        context.Refresh();

        var orders = context.GetObject<OrderService>();
        #endregion

        Assert.That(orders.Report(), Is.EqualTo("Open orders: books, coffee"));
        Assert.That(() => context.Refresh(), Throws.InvalidOperationException);
    }

    [Test]
    public void Xml()
    {
        #region container-xml
        using var context = new XmlApplicationContext("file://~/objects.xml");

        var orders = context.GetObject<OrderService>();
        #endregion

        Assert.That(orders.Report(), Is.EqualTo("Open orders: books, coffee"));
    }

    [Test]
    public void SeveralOfOneType()
    {
        using var context = Start(typeof(TwoRepositories));

        Assert.That(() => context.GetObject<IOrderRepository>(), Throws.TypeOf<ObjectDefinitionStoreException>());
        Assert.That(() => context.GetObject<OrderService>(), Throws.TypeOf<NoSuchObjectDefinitionException>());
        Assert.That(context.GetObject<IOrderRepository>("Archive"), Is.Not.Null);
        Assert.That(() => context.GetObject<IOrderRepository>("archive"), Throws.TypeOf<NoSuchObjectDefinitionException>());
        Assert.That(context.GetObjects<IOrderRepository>().Keys, Is.EquivalentTo(new[] { "Open", "Archive" }));
        Assert.That(context.ContainsObject("Open"), Is.True);
    }

    [Test]
    public void MistakeInXmlNamesTheObjectAndTheLine()
    {
        Assert.That(() => new XmlApplicationContext("file://~/Container/container-mistake.xml"),
            Throws.InstanceOf<Spring.Objects.ObjectsException>().With.Message.Contains("'orderService'").And.Message.Contains("container-mistake.xml] line 4"));
    }

    [Test]
    public void DisposedContainerStillAnswers()
    {
        var context = Start(typeof(ShopConfiguration));
        var before = context.GetObject<OrderService>();
        context.Dispose();

        Assert.That(context.GetObject<OrderService>(), Is.Not.SameAs(before));
    }

    [Test]
    public void Registry()
    {
        ContextRegistry.Clear();
        using (var context = Start(typeof(ShopConfiguration)))
        {
            #region container-registry
            ContextRegistry.RegisterContext(context); // once, after the start

            var orders = ContextRegistry.GetContext().GetObject<OrderService>();
            #endregion

            Assert.That(orders, Is.SameAs(context.GetObject<OrderService>()));
        }

        Assert.That(ContextRegistry.IsContextRegistered("spring.root"), Is.False);
    }

    [Test]
    public void ChildSeesItsParent()
    {
        using var parent = new XmlApplicationContext("file://~/objects.xml");
        using var child = new XmlApplicationContext(parent, "file://~/Container/container-child.xml");

        Assert.That(child.GetObject<OrderService>("orderService"), Is.SameAs(parent.GetObject("orderService")));
        Assert.That(parent.ContainsObject("childService"), Is.False);
    }

    [Test]
    public void ChildOfAContainerWithConfigurationClassesStarts()
    {
        using var parent = Start(typeof(ShopConfiguration));
        using var child = new GenericApplicationContext(parent);
        child.Refresh();

        Assert.That(child.GetObject("OrderService"), Is.SameAs(parent.GetObject("OrderService")));
    }

    private static CodeConfigApplicationContext Start(Type configuration)
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == configuration);
        context.Refresh();
        return context;
    }
}
