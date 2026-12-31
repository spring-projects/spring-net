using NUnit.Framework;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// What an object factory says about an <see cref="IFactoryObject"/> and about what it makes, and what it creates at
/// startup.
/// </summary>
[TestFixture]
public class FactoryObjectAnswerTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void GetTypeOfTheFactoryIsItsOwnTypeAlsoOnceItExists(bool registered)
    {
        var factory = With(typeof(SharedFactory), registered);
        factory.GetObject("product");

        Assert.That(factory.GetType("&product"), Is.EqualTo(typeof(SharedFactory)));
        Assert.That(factory.GetType("product"), Is.EqualTo(typeof(Product)));
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void IsPrototypeSpeaksOfTheProductAndNotOfTheSharedFactory(bool registered, bool exists)
    {
        var factory = With(typeof(FreshFactory), registered);
        if (exists)
        {
            factory.GetObject("product");
        }

        Assert.That(factory.IsPrototype("product"), Is.True);
        Assert.That(factory.IsPrototype("&product"), Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void IsPrototypeIsFalseForASharedProduct(bool registered)
    {
        var factory = With(typeof(SharedFactory), registered);

        Assert.That(factory.IsPrototype("product"), Is.False);
        Assert.That(factory.IsPrototype("&product"), Is.False);
    }

    [Test]
    public void IsPrototypeKnowsARegisteredObjectAndAnUnknownName()
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterSingleton("registered", new Product());

        Assert.That(factory.IsPrototype("registered"), Is.False);
        Assert.That(() => factory.IsPrototype("unknown"), Throws.TypeOf<NoSuchObjectDefinitionException>());
    }

    [Test]
    public void IsPrototypeAsksAFactoryThatAFactoryMethodMakes()
    {
        var factory = MadeBy(nameof(Maker.Fresh));

        Assert.That(factory.IsPrototype("product"), Is.True);
        Assert.That(factory.IsPrototype("&product"), Is.False);
    }

    [Test]
    public void StartupTakesAnOrdinaryObjectThatAFactoryClassMakes()
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("product",
            new RootObjectDefinition(typeof(SharedFactory)) { FactoryMethodName = nameof(SharedFactory.OneProduct) });

        factory.PreInstantiateSingletons();

        Assert.That(factory.ContainsSingleton("product"), Is.True);
        Assert.That(factory.GetObject("product"), Is.TypeOf<Product>());
    }

    [TestCase(nameof(Maker.Fresh), 0)]
    [TestCase(nameof(Maker.Shared), 1)]
    public void StartupAsksAFactoryThatAStaticFactoryMethodMakes(string method, int productsMade)
    {
        var factory = MadeBy(method);

        factory.PreInstantiateSingletons();

        Assert.That(((ProductFactory) factory.GetObject("&product")).Made, Is.EqualTo(productsMade));
    }

    // "product" is a factory object: a definition, or an instance that the application registers itself
    private static DefaultListableObjectFactory With(Type factoryType, bool registered)
    {
        var factory = new DefaultListableObjectFactory();
        if (registered)
        {
            factory.RegisterSingleton("product", Activator.CreateInstance(factoryType));
        }
        else
        {
            factory.RegisterObjectDefinition("product", new RootObjectDefinition(factoryType));
        }

        return factory;
    }

    private static DefaultListableObjectFactory MadeBy(string method)
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("product", new RootObjectDefinition(typeof(Maker)) { FactoryMethodName = method });
        return factory;
    }

    public static class Maker
    {
        public static ProductFactory Shared() => new SharedFactory();

        public static ProductFactory Fresh() => new FreshFactory();
    }

    public abstract class ProductFactory : IFactoryObject
    {
        private Product _product;

        /// <summary>How many products it has made.</summary>
        public int Made { get; private set; }

        public abstract bool IsSingleton { get; }

        public Type ObjectType => typeof(Product);

        public object GetObject() => IsSingleton ? _product ??= Make() : Make();

        private Product Make()
        {
            Made++;
            return new Product();
        }
    }

    public class SharedFactory : ProductFactory
    {
        public override bool IsSingleton => true;

        public static Product OneProduct() => new Product();
    }

    public class FreshFactory : ProductFactory
    {
        public override bool IsSingleton => false;
    }

    public class Product;
}
