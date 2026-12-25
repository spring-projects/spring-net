using NUnit.Framework;
using Shop.Tests;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core;
using Spring.Core.IO;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Xml;
using Spring.Testing.NUnit;

namespace Shop.WithContainer;

#region testing-nunit
[TestFixture]
public class OrderServiceTests : AbstractDependencyInjectionSpringContextTests
{
    protected override string[] ConfigLocations => ["file://~/objects.xml"];

    // Set before each test, with the object of this type.
    public OrderService Orders { get; set; }

    [Test]
    public void ReportsOpenOrders()
    {
        Assert.That(Orders.Report(), Is.EqualTo("Open orders: books, coffee"));
    }
}
#endregion

#region testing-configuration-class
public abstract class ShopTests : AbstractDependencyInjectionSpringContextTests
{
    // Only a name here: tests with the same name share one container.
    protected override string[] ConfigLocations => ["ShopConfiguration"];

    protected override IConfigurableApplicationContext LoadContextLocations(string[] locations)
    {
        var context = new CodeConfigApplicationContext();
        context.Register<ShopConfiguration>();
        context.Refresh();
        return context;
    }
}
#endregion

[TestFixture]
public class ConfigurationClassTests : ShopTests
{
    public OrderService Orders { get; set; }

    [Test, Repeat(2)]
    public void ReportsOpenOrders() => Assert.That(Orders.Report(), Is.EqualTo("Open orders: books, coffee"));

    [Test]
    public void SetDirtyFindsTheContainer()
    {
        var before = applicationContext;
        SetDirty();
        SetUp();

        Assert.That(applicationContext, Is.Not.SameAs(before));
    }
}

public class NoOrders : IOrderRepository
{
    public IReadOnlyList<string> OpenOrders() => [];
}

#region testing-replace-code
[Configuration]
public class TestConfiguration : ShopConfiguration
{
    public override IOrderRepository OrderRepository() => new NoOrders();
}
#endregion

[TestFixture]
public class ReplacedObjectTests : AbstractDependencyInjectionSpringContextTests
{
    #region testing-replace
    // Both files define orderRepository, and the later one wins.
    protected override string[] ConfigLocations => ["file://~/objects.xml", "file://~/Testing/no-orders.xml"];
    #endregion

    public OrderService Orders { get; set; }

    [Test]
    public void ReportsNothing() => Assert.That(Orders.Report(), Is.EqualTo("Open orders: "));
}

public class ReplacedInCodeTests
{
    [Test]
    public void ReportsNothing()
    {
        using var context = new CodeConfigApplicationContext();
        context.Register<TestConfiguration>();
        context.Refresh();

        Assert.That(context.GetObject<OrderService>().Report(), Is.EqualTo("Open orders: "));
        Assert.That(context.GetObjectNamesForType(typeof(IOrderRepository)), Has.Count.EqualTo(1));
    }
}

#region testing-cleanup
[SetUpFixture]
public class ContainerCleanup
{
    [OneTimeTearDown]
    public void DisposeContainers() => AbstractSpringContextTests.ClearContextCache();
}
#endregion

// What the page says about the base class.
public class BaseClassTests
{
    private abstract class Fixture : AbstractDependencyInjectionSpringContextTests
    {
        protected override string[] ConfigLocations => ["file://~/objects.xml"];
        public IApplicationContext Context() => applicationContext;
    }

    private class First : Fixture;

    private class Second : Fixture;

    private class NeedsMore : Fixture
    {
        public Uri Missing { get; set; }
    }

    private class WithoutCheck : Fixture
    {
        public WithoutCheck() => DependencyCheck = false;
        public Uri Missing { get; set; }
        public string Text { get; set; }
    }

    private class WithSimpleProperties : Fixture
    {
        public OrderService Orders { get; private set; }
        public string Text { get; set; }
        public int Number { get; set; } = 3;
        public bool Flag { get; set; } = true;
    }

    private class TwoOfAType : Fixture
    {
        protected override string[] ConfigLocations => ["file://Testing/two-repositories.xml"];
        public IOrderRepository Repository { get; set; }
    }

    private class ByName : Fixture
    {
        public ByName() => AutowireMode = Spring.Objects.Factory.Config.AutoWiringMode.ByName;
        protected override string[] ConfigLocations => ["file://Testing/two-repositories.xml"];
        public IOrderRepository Archive { get; set; }
    }

    [Test]
    public void FixturesWithTheSameLocationsShareAContainer()
    {
        var first = new First();
        var second = new Second();
        first.SetUp();
        second.SetUp();
        Assert.That(second.Context(), Is.SameAs(first.Context()));

        var before = first.Context();
        first.SetDirty();
        second.SetUp();
        Assert.That(second.Context(), Is.Not.SameAs(before));
        Assert.That(ContextRegistry.IsContextRegistered(second.Context().Name));
    }

    [Test]
    public void MissingObject() =>
        Assert.That(() => new NeedsMore().SetUp(), Throws.TypeOf<UnsatisfiedDependencyException>());

    [Test]
    public void MissingObjectWithoutTheCheck() => Assert.That(() => new WithoutCheck().SetUp(), Throws.Nothing);

    [Test]
    public void SimpleTypesAreLeftAloneAndPrivateSettersAreNot()
    {
        var fixture = new WithSimpleProperties();
        fixture.SetUp();

        Assert.That(fixture.Orders, Is.Not.Null);
        Assert.That((fixture.Text, fixture.Number, fixture.Flag), Is.EqualTo(((string) null, 3, true)));
    }

    #region testing-container-starts
    [Test]
    public void ContainerStarts()
    {
        using var context = new XmlApplicationContext("file://~/objects.xml");
    }
    #endregion

    [TestCase("", true)]
    [TestCase("singleton='false'", false)]
    [TestCase("lazy-init='true'", false)]
    public void TheStartFindsMissingTypesOfSingletonsOnly(string attribute, bool found)
    {
        using var context = new GenericApplicationContext();
        new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource(
            $"<objects xmlns='http://www.springframework.net'><object id='missing' type='Shop.Missing, Shop' {attribute} /></objects>"));

        Assert.That(context.Refresh, found ? Throws.TypeOf<CannotLoadObjectTypeException>() : Throws.Nothing);
        if (!found)
        {
            Assert.That(() => context.GetObject("missing"), Throws.TypeOf<CannotLoadObjectTypeException>());
        }
    }

    [Test]
    public void TwoObjectsOfTheType() =>
        Assert.That(() => new TwoOfAType().SetUp(), Throws.TypeOf<UnsatisfiedDependencyException>());

    [Test]
    public void InjectionByName()
    {
        var fixture = new ByName();
        fixture.DependencyCheck = false;
        fixture.SetUp();
        Assert.That(fixture.Archive, Is.TypeOf<NoOrders>());
    }
}
