/*
 * Copyright 2002-2026 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Text;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;
using Spring.Stereotype;

namespace Spring.Context.Attributes;

/// <summary>
/// Factory objects that are prototypes.
/// </summary>
[TestFixture]
public class PrototypeFactoryObjectTests
{
    [TestCase("Typed")]
    [TestCase("Untyped")]
    public void GivesWhatANewFactoryMakes(string name)
    {
        using CodeConfigApplicationContext context = Start();

        var first = (Product) context.GetObject(name);
        var second = (Product) context.GetObject(name);

        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(second.Factory, Is.Not.SameAs(first.Factory));
        Assert.That(first.Factory.Dependency, Is.SameAs(context.GetObject("Dependency")));
        object factory = context.GetObject("&" + name);
        object otherFactory = context.GetObject("&" + name);
        Assert.That(factory, Is.InstanceOf<ProductFactory>().And.Not.SameAs(otherFactory));
    }

    [Test]
    public void ChecksTheRequiredTypeAgainstWhatIsGiven()
    {
        using CodeConfigApplicationContext context = Start();

        Assert.That(context.GetObject("Typed", typeof(Product)), Is.InstanceOf<Product>());
        Assert.That(context.GetObject("Untyped", typeof(Product)), Is.InstanceOf<Product>());
        Assert.That(context.GetObject("&Typed", typeof(ProductFactory)), Is.InstanceOf<ProductFactory>());
        Assert.That(() => context.GetObject("Typed", typeof(ProductFactory)), Throws.InstanceOf<ObjectNotOfRequiredTypeException>());
    }

    [Test]
    public void IsAPrototypeUnderBothNames()
    {
        using CodeConfigApplicationContext context = Start();

        foreach (string name in new[] { "Typed", "&Typed" })
        {
            Assert.That(context.IsPrototype(name), Is.True, name);
            Assert.That(context.IsSingleton(name), Is.False, name);
        }
    }

    [Test]
    public void LookupByTypeFindsTheFactoryButNotWhatItMakes()
    {
        using CodeConfigApplicationContext context = Start();

        Assert.That(context.GetObjectNamesForType(typeof(Product)), Is.Empty);
        Assert.That(context.GetObjectNamesForType(typeof(ProductFactory)), Is.EqualTo(new[] { "&Typed" }));
        Assert.That(context.GetType("Typed"), Is.Null);
        Assert.That(context.GetType("&Typed"), Is.EqualTo(typeof(ProductFactory)));
        Assert.That(context.IsTypeMatch("Typed", typeof(Product)), Is.False);
        Assert.That(context.IsTypeMatch("Typed", typeof(ProductFactory)), Is.False);
        Assert.That(context.IsTypeMatch("&Typed", typeof(ProductFactory)), Is.True);
        // the container knows no more than the return type of the method
        Assert.That(context.GetType("Untyped"), Is.EqualTo(typeof(object)));
    }

    [Test]
    public void CallOfTheMethodGivesWhatItsReturnTypeSays()
    {
        using CodeConfigApplicationContext context = Start();

        var calls = (Calls) context.GetObject("Calls");

        Assert.That(calls.Typed, Is.InstanceOf<ProductFactory>());
        Assert.That(calls.Untyped, Is.InstanceOf<Product>());
    }

    [Test]
    public void FactoryAndProductGoThroughTheSameStepsAsThoseOfASingleton()
    {
        CodeConfigApplicationContext context = Start();
        var processed = new Recorder();
        context.ObjectFactory.AddObjectPostProcessor(processed);

        var product = (Product) context.GetObject("Typed");
        ProductFactory factory = product.Factory;
        context.Dispose();

        Assert.That(factory.Initializations, Is.EqualTo(1));
        Assert.That(processed.BeforeInitialization, Has.Exactly(1).SameAs(factory).And.None.SameAs(product));
        Assert.That(processed.AfterInitialization, Has.Exactly(1).SameAs(factory).And.Exactly(1).SameAs(product));
        Assert.That(factory.Disposed, Is.False);
        Assert.That(product.Disposed, Is.False);
    }

    [TestCase("fromStaticMethod")]
    [TestCase("fromMethodOfAnObject")]
    public void FactoryMethodInXmlGivesWhatTheFactoryMakes(string name)
    {
        XmlObjectFactory factory = LoadXml();

        var product = (Product) factory.GetObject(name);

        Assert.That(product.Factory.Origin, Is.EqualTo("xml"));
        Assert.That(factory.GetObject(name), Is.Not.SameAs(product));
        Assert.That(factory.GetObject("&" + name), Is.InstanceOf<ProductFactory>());
        Assert.That(factory.GetType(name), Is.Null);
    }

    [Test]
    public void ArgumentsDoNotChangeWhatADefinitionGives()
    {
        XmlObjectFactory factory = LoadXml();
        object[] arguments = { "given" };

        var product = (Product) factory.GetObject("fromStaticMethod", arguments);

        Assert.That(product.Factory.Origin, Is.EqualTo("given"));
        // a singleton with arguments gives the factory, as before
        Assert.That(factory.GetObject("singleton", arguments), Is.InstanceOf<ProductFactory>());
        Assert.That(factory.GetObject("singleton"), Is.InstanceOf<Product>());
    }

    [Test]
    public void DefinitionThatNamesTheClassOfTheFactoryStaysRejected()
    {
        using var factory = new DefaultListableObjectFactory();
        var definition = new RootObjectDefinition(typeof(ProductFactory)) { IsSingleton = false };

        Assert.That(() => factory.RegisterObjectDefinition("factory", definition),
            Throws.InstanceOf<ObjectDefinitionStoreException>());
    }

    [TestCase(3)]
    [TestCase(5)]
    [TestCase(7)]
    public void LookupByTypeRunsNoFactoryMethodOfAPrototype(int count)
    {
        using var factory = new DefaultListableObjectFactory();
        FactoryMaker maker = AddAutowiringAndMaker(factory);
        for (int i = 0; i < count; i++)
        {
            factory.RegisterObjectDefinition("factory" + i, PrototypeOf(nameof(FactoryMaker.Create)));
        }

        Assert.That(factory.GetObjectNamesForType(typeof(Product)), Is.Empty);
        Assert.That(factory.GetObjectNamesForType(typeof(ProductFactory)), Has.Count.EqualTo(count).And.All.StartsWith("&"));
        Assert.That(maker.Made, Is.Empty);
    }

    [TestCase(typeof(MemberLink<>), 3)]
    [TestCase(typeof(MemberLink<>), 5)]
    [TestCase(typeof(MemberLink<>), 7)]
    [TestCase(typeof(ConstructedLink<>), 3)]
    [TestCase(typeof(ConstructedLink<>), 5)]
    [TestCase(typeof(ConstructedLink<>), 7)]
    public void LookupByTypeCreatesNoPrototypeFactory(Type link, int count)
    {
        using var factory = new DefaultListableObjectFactory();
        CreationCounter creations = AddAutowiringAndCounter(factory);
        Type made = RegisterChain(factory, link, count);
        Type factoryType = link.MakeGenericType(made.GetGenericArguments());

        Assert.That(factory.GetObjectNamesForType(made), Is.Empty);
        Assert.That(factory.GetObjectNamesForType(factoryType), Is.EqualTo(new[] { "&link0" }));
        Assert.That(factory.GetType("link0"), Is.Null);
        Assert.That(creations.Factories, Is.Zero);
        // by name, the last of the chain gives what it makes
        Assert.That(factory.GetObject("link" + (count - 1)), Is.InstanceOf<Made<Dependency>>());
    }

    /// <summary>
    /// A factory that the container makes only to learn its type can need an object that needs the factory object which
    /// is being created, and gets what it makes before it is configured.
    /// </summary>
    [Test]
    public void LookupByTypeBuildsNothingThatAPrototypeFactoryNeeds()
    {
        using var factory = new DefaultListableObjectFactory();
        AddAutowiringAndMaker(factory);
        factory.RegisterObjectDefinition("connections", new RootObjectDefinition(typeof(ConnectionFactory)));
        factory.RegisterObjectDefinition("settings", new RootObjectDefinition(typeof(Settings)));
        var reports = new RootObjectDefinition(typeof(Reports));
        reports.ConstructorArgumentValues.AddNamedArgumentValue("connection", new RuntimeObjectReference("connections"));
        factory.RegisterObjectDefinition("reports", reports);
        RootObjectDefinition report = PrototypeOf(nameof(FactoryMaker.CreateReport));
        report.ConstructorArgumentValues.AddNamedArgumentValue("reports", new RuntimeObjectReference("reports"));
        factory.RegisterObjectDefinition("report", report);

        var connection = (Connection) factory.GetObject("connections");

        Assert.That(connection.Settings, Is.Not.Null);
        Assert.That(((Reports) factory.GetObject("reports")).Connection, Is.SameAs(connection));
    }

    [Test]
    public void ScannedComponentThatIsAPrototypeGivesWhatTheFactoryMakes()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(ScannedFactory));

        var product = (Product) context.GetObject("scanned");

        Assert.That(context.GetObject("scanned"), Is.InstanceOf<Product>().And.Not.SameAs(product));
        Assert.That(context.GetObject("&scanned"), Is.InstanceOf<ScannedFactory>().And.Not.SameAs(product.Factory));
        Assert.That(context.GetType("scanned"), Is.Null);
    }

    [Test]
    public void ChildThatMakesAFactoryDefinitionAPrototypeGivesWhatTheFactoryMakes()
    {
        using var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("parent", new RootObjectDefinition(typeof(ProductFactory)));
        factory.RegisterObjectDefinition("child", new ChildObjectDefinition("parent") { IsSingleton = false });

        var product = (Product) factory.GetObject("child");

        Assert.That(factory.GetObject("child"), Is.InstanceOf<Product>().And.Not.SameAs(product));
        Assert.That(factory.GetObject("&child"), Is.InstanceOf<ProductFactory>().And.Not.SameAs(product.Factory));
        Assert.That(factory.GetType("child"), Is.Null);
    }

    [Test]
    public void ContainsTheFactoryOfAFactoryMethodBeforeItIsCreated()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(LazyFactories));
        Assert.That(context.ObjectFactory.ContainsSingleton("Waiting"), Is.False);

        Assert.That(context.ContainsObject("&Waiting"), Is.True);
        Assert.That(context.ContainsObject("&Anew"), Is.True);
        Assert.That(context.ContainsObject("&Plain"), Is.False);
    }

    private static CreationCounter AddAutowiringAndCounter(DefaultListableObjectFactory factory)
    {
        AddAutowiringAndMaker(factory);
        var counter = new CreationCounter();
        factory.AddObjectPostProcessor(counter);
        return counter;
    }

    /// <summary>
    /// Registers prototype factories link0, link1 and so on, each of which needs what the next one makes. The last one
    /// needs the <see cref="Dependency"/>.
    /// </summary>
    /// <returns>The type of what link0 makes.</returns>
    private static Type RegisterChain(DefaultListableObjectFactory factory, Type link, int count)
    {
        factory.RegisterObjectDefinition("dependency", new RootObjectDefinition(typeof(Dependency)));
        Type needed = typeof(Dependency);
        for (int i = count - 1; i >= 0; i--)
        {
            factory.RegisterObjectDefinition("link" + i, new ScannedGenericObjectDefinition(link.MakeGenericType(needed), null));
            needed = typeof(Made<>).MakeGenericType(needed);
        }

        return needed;
    }

    private static FactoryMaker AddAutowiringAndMaker(DefaultListableObjectFactory factory)
    {
        factory.AddObjectPostProcessor(new AutowiredAttributeObjectPostProcessor { ObjectFactory = factory });
        var maker = new FactoryMaker();
        factory.RegisterSingleton("maker", maker);
        return maker;
    }

    private static RootObjectDefinition PrototypeOf(string method) =>
        new() { FactoryObjectName = "maker", FactoryMethodName = method, IsSingleton = false };

    private static CodeConfigApplicationContext Start() => ConfigurationClassStarter.Start(typeof(Factories));

    private static XmlObjectFactory LoadXml()
    {
        string type = $"{typeof(ProductFactories).FullName}, {typeof(ProductFactories).Assembly.GetName().Name}";
        string xml = $"""
                      <objects xmlns="http://www.springframework.net">
                        <object id="factories" type="{type}" />
                        <object id="fromStaticMethod" type="{type}" factory-method="CreateStatic" singleton="false">
                          <constructor-arg name="origin" value="xml" />
                        </object>
                        <object id="fromMethodOfAnObject" factory-object="factories" factory-method="Create" singleton="false">
                          <constructor-arg name="origin" value="xml" />
                        </object>
                        <object id="singleton" factory-object="factories" factory-method="Create">
                          <constructor-arg name="origin" value="xml" />
                        </object>
                      </objects>
                      """;
        return new XmlObjectFactory(new InputStreamResource(new MemoryStream(Encoding.UTF8.GetBytes(xml)), "test"));
    }

    public class Dependency;

    public class Product : IDisposable
    {
        public ProductFactory Factory { get; set; }

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    public class ProductFactory : IFactoryObject, IInitializingObject, IDisposable
    {
        public string Origin { get; set; }

        [Autowired(Required = false)]
        public Dependency Dependency { get; set; }

        public int Initializations { get; private set; }

        public bool Disposed { get; private set; }

        public object GetObject() => new Product { Factory = this };

        public Type ObjectType => typeof(Product);

        public bool IsSingleton => true;

        public void AfterPropertiesSet() => Initializations++;

        public void Dispose() => Disposed = true;
    }

    public class ProductFactories
    {
        public static ProductFactory CreateStatic(string origin) => new() { Origin = origin };

        public ProductFactory Create(string origin) => new() { Origin = origin };
    }

    public class FactoryMaker
    {
        public List<ProductFactory> Made { get; } = [];

        public ProductFactory Create()
        {
            var made = new ProductFactory();
            Made.Add(made);
            return made;
        }

        public ProductFactory CreateReport(Reports reports) => Create();
    }

    public class Settings;

    public class Connection(Settings settings)
    {
        public Settings Settings => settings;
    }

    public class ConnectionFactory : IFactoryObject
    {
        [Autowired]
        public Settings Settings { get; set; }

        public object GetObject() => new Connection(Settings);

        public Type ObjectType => typeof(Connection);

        public bool IsSingleton => true;
    }

    public class Reports(Connection connection)
    {
        public Connection Connection => connection;
    }

    public class Made<TNeeded>(TNeeded needed)
    {
        public TNeeded Needed => needed;
    }

    [Scope(ObjectScope.Prototype)]
    public class MemberLink<TNeeded> : IFactoryObject
    {
        [Autowired]
        public TNeeded Needed { get; set; }

        public object GetObject() => new Made<TNeeded>(Needed);

        public Type ObjectType => typeof(Made<TNeeded>);

        public bool IsSingleton => true;
    }

    [Scope(ObjectScope.Prototype)]
    public class ConstructedLink<TNeeded> : IFactoryObject
    {
        private readonly TNeeded _needed;

        [Autowired]
        public ConstructedLink(TNeeded needed) => _needed = needed;

        public object GetObject() => new Made<TNeeded>(_needed);

        public Type ObjectType => typeof(Made<TNeeded>);

        public bool IsSingleton => true;
    }

    private sealed class CreationCounter : InstantiationAwareObjectPostProcessorAdapter
    {
        public int Factories { get; private set; }

        public override object PostProcessBeforeInstantiation(Type objectType, string objectName)
        {
            if (typeof(IFactoryObject).IsAssignableFrom(objectType))
            {
                Factories++;
            }

            return null;
        }
    }

    /// <summary>
    /// Abstract, so that the scans of other fixtures leave it out.
    /// </summary>
    [Component("scanned"), Scope(ObjectScope.Prototype)]
    public abstract class ScannedFactory : ProductFactory;

    [Configuration]
    public abstract class LazyFactories
    {
        [ObjectDef, Lazy]
        public virtual ProductFactory Waiting() => new();

        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual ProductFactory Anew() => new();

        [ObjectDef, Lazy]
        public virtual Dependency Plain() => new();
    }

    public class Calls(object typed, object untyped)
    {
        public object Typed => typed;

        public object Untyped => untyped;
    }

    [Configuration]
    public abstract class Factories
    {
        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual ProductFactory Typed() => new();

        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual object Untyped() => new ProductFactory();

        [ObjectDef]
        public virtual Dependency Dependency() => new();

        [ObjectDef, Lazy]
        public virtual Calls Calls() => new(Typed(), Untyped());
    }

    private sealed class Recorder : IObjectPostProcessor
    {
        public List<object> BeforeInitialization { get; } = [];

        public List<object> AfterInitialization { get; } = [];

        public object PostProcessBeforeInitialization(object instance, string name)
        {
            BeforeInitialization.Add(instance);
            return instance;
        }

        public object PostProcessAfterInitialization(object instance, string objectName)
        {
            AfterInitialization.Add(instance);
            return instance;
        }
    }
}
