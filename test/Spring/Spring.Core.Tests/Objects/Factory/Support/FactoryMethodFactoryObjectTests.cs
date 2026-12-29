using NUnit.Framework;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// What an object factory says about an <see cref="IFactoryObject"/> that a factory method makes. The definition of
/// such an object names the class of the method or no class, not that of the factory.
/// </summary>
[TestFixture]
public class FactoryMethodFactoryObjectTests
{
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void IsSingletonAsksTheFactoryObject(bool instanceMethod, bool singletonProduct)
    {
        var factory = Factory(instanceMethod, singletonProduct ? "Shared" : "Fresh");

        Assert.That(factory.IsSingleton("&product"), Is.True);
        Assert.That(factory.IsSingleton("product"), Is.EqualTo(singletonProduct));
    }

    [Test]
    public void IsSingletonKnowsAnOrdinaryObjectThatAFactoryClassMakes()
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("product",
            new RootObjectDefinition(typeof(ProductFactory)) { FactoryMethodName = nameof(ProductFactory.OneProduct) });

        Assert.That(factory.IsSingleton("product"), Is.True);
        Assert.That(factory.IsSingleton("&product"), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TypeQuestionsKnowTheFactoryObject(bool instanceMethod)
    {
        var factory = Factory(instanceMethod, "Fresh");

        Assert.That(factory.ContainsObject("&product"), Is.True);
        Assert.That(factory.GetType("&product"), Is.EqualTo(typeof(ProductFactory)));
        Assert.That(factory.IsTypeMatch("&product", typeof(ProductFactory)), Is.True);
        Assert.That(factory.GetType("product"), Is.EqualTo(typeof(Product)));
        Assert.That(factory.IsTypeMatch("product", typeof(Product)), Is.True);
    }

    private static DefaultListableObjectFactory Factory(bool instanceMethod, string method)
    {
        var factory = new DefaultListableObjectFactory();
        if (instanceMethod)
        {
            factory.RegisterObjectDefinition("maker", new RootObjectDefinition(typeof(Maker)));
            factory.RegisterObjectDefinition("product",
                new RootObjectDefinition { FactoryObjectName = "maker", FactoryMethodName = method });
        }
        else
        {
            factory.RegisterObjectDefinition("product",
                new RootObjectDefinition(typeof(Maker)) { FactoryMethodName = "Static" + method });
        }

        return factory;
    }

    public class Maker
    {
        public static ProductFactory StaticShared() => new ProductFactory(true);

        public static ProductFactory StaticFresh() => new ProductFactory(false);

        public ProductFactory Shared() => new ProductFactory(true);

        public ProductFactory Fresh() => new ProductFactory(false);
    }

    public class ProductFactory : IFactoryObject
    {
        private Product _product;

        public ProductFactory(bool singleton)
        {
            IsSingleton = singleton;
        }

        public static Product OneProduct() => new Product();

        public bool IsSingleton { get; }

        public Type ObjectType => typeof(Product);

        public object GetObject() => IsSingleton ? _product ??= new Product() : new Product();
    }

    public class Product;
}
