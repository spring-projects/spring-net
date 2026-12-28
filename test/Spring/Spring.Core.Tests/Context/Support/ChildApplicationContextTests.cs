using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Events;
using Spring.Objects.Events;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;

namespace Spring.Context.Support;

/// <summary>
/// A context with a parent applies its own post-processors and listeners when it starts, not those of the parent.
/// </summary>
[TestFixture]
public class ChildApplicationContextTests
{
    [Test]
    public void ChildOfAContextWithConfigurationClassesStarts()
    {
        using var parent = new CodeConfigApplicationContext();
        parent.ScanWithTypeFilter(type => type == typeof(TheImportedConfigurationClass));
        parent.Refresh();
        using var child = new GenericApplicationContext(parent);

        Assert.That(child.Refresh, Throws.Nothing);
        Assert.That(child.GetObject("AnImportedType"), Is.SameAs(parent.GetObject("AnImportedType")));
    }

    [Test]
    public void ChildWithConfigurationClassesOfItsOwnStarts()
    {
        using var parent = new CodeConfigApplicationContext();
        parent.ScanWithTypeFilter(type => type == typeof(TheImportedConfigurationClass));
        parent.Refresh();
        using var child = new CodeConfigApplicationContext(parent);
        child.ScanWithTypeFilter(type => type == typeof(TheConfigurationClass));

        child.Refresh();

        Assert.That(child.GetObject("TheName"), Is.InstanceOf<SingleNamedObject>());
        Assert.That(parent.ContainsObject("TheName"), Is.False);
    }

    [Test]
    public void ListenerOfTheParentHearsAnEventOfTheChildOnce()
    {
        using var parent = Context(null, ("parentListener", typeof(Listener)));
        using var child = Context(parent, ("childListener", typeof(Listener)));

        child.PublishEvent(this, new SomethingHappened());

        Assert.That(parent.GetObject<Listener>("parentListener").Heard, Is.EqualTo(1));
        Assert.That(child.GetObject<Listener>("childListener").Heard, Is.EqualTo(1));
    }

    [Test]
    public void FactoryObjectThatListensHearsTheEventsOfItsContext([Values] bool inChild, [Values] bool madeByMethod)
    {
        using var parent = Context(null);
        using var context = inChild ? new GenericApplicationContext(parent) : new GenericApplicationContext();
        context.RegisterObjectDefinition("configuration", new RootObjectDefinition(typeof(ListenerConfiguration)));
        context.RegisterObjectDefinition("factory", madeByMethod
            ? new RootObjectDefinition { FactoryObjectName = "configuration", FactoryMethodName = nameof(ListenerConfiguration.Factory) }
            : new RootObjectDefinition(typeof(ListeningFactory)));
        context.Refresh();

        context.PublishEvent(this, new SomethingHappened());

        Assert.That(((Listener) context.GetObject("&factory")).Heard, Is.EqualTo(1));
    }

    [Test]
    public void ObjectPostProcessorOfTheParentLeavesTheObjectsOfTheChild()
    {
        using var parent = Context(null, ("parentProcessor", typeof(ObjectRecorder)));
        using var child = Context(parent, ("childProcessor", typeof(ObjectRecorder)), ("ofTheChild", typeof(object)));

        Assert.That(parent.GetObject<ObjectRecorder>("parentProcessor").Seen, Has.No.Member("ofTheChild"));
        Assert.That(child.GetObject<ObjectRecorder>("childProcessor").Seen, Has.Member("ofTheChild"));
    }

    [TestCase(typeof(FactoryRecorder))]
    [TestCase(typeof(PriorityFactoryRecorder))]
    [TestCase(typeof(RegistryRecorder))]
    public void ObjectFactoryPostProcessorOfTheParentLeavesTheDefinitionsOfTheChild(Type processorType)
    {
        using var parent = Context(null, ("processor", processorType));
        var processor = parent.GetObject<FactoryRecorder>("processor");

        using var child = Context(parent);

        Assert.That(processor.Factories, Is.EqualTo(new[] { parent.ObjectFactory }));
    }

    [Test]
    public void EventRegistryAwareObjectOfTheParentKeepsItsRegistry()
    {
        using var parent = Context(null, ("aware", typeof(RegistryAware)));
        var aware = parent.GetObject<RegistryAware>("aware");

        using var child = Context(parent);

        Assert.That(aware.EventRegistry, Is.SameAs(parent.EventRegistry));
    }

    [Test]
    public void LookupByTypeStillIncludesTheDefinitionsOfTheParent()
    {
        using var parent = Context(null, ("parentListener", typeof(Listener)));
        using var child = Context(parent, ("childListener", typeof(Listener)));

        Assert.That(child.GetObjectNamesForType(typeof(Listener)), Is.EquivalentTo(new[] { "childListener", "parentListener" }));
        Assert.That(child.GetObjectsOfType(typeof(Listener)).Keys, Is.EquivalentTo(new[] { "childListener", "parentListener" }));
    }

    [Test]
    public void ListenerThatIsBeingCreatedIsLeftOutOfTheStart()
    {
        using var context = new GenericApplicationContext();
        context.RegisterObjectDefinition("z", new RootObjectDefinition(typeof(NeedsListener)));
        var listener = new RootObjectDefinition(typeof(ListenerWithConstructor));
        listener.ConstructorArgumentValues.AddGenericArgumentValue(new RuntimeObjectReference("z"));
        context.RegisterObjectDefinition("l", listener);
        AttributeConfigUtils.RegisterAttributeConfigProcessors((IObjectDefinitionRegistry) context.ObjectFactory);

        Assert.That(context.Refresh, Throws.Nothing);
        Assert.That(context.GetObject<NeedsListener>("z").Listener, Is.SameAs(context.GetObject("l")));
    }

    private static GenericApplicationContext Context(IApplicationContext parent, params (string Name, Type Type)[] objects)
    {
        var context = new GenericApplicationContext(parent);
        foreach (var (name, type) in objects)
        {
            context.RegisterObjectDefinition(name, new RootObjectDefinition(type));
        }

        context.Refresh();
        return context;
    }

    public class SomethingHappened : ApplicationEventArgs;

    public class Listener : IApplicationEventListener
    {
        public int Heard { get; private set; }

        public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
        {
            if (e is SomethingHappened)
            {
                Heard++;
            }
        }
    }

    public class ListeningFactory : Listener, IFactoryObject
    {
        public Type ObjectType => typeof(object);

        public bool IsSingleton => true;

        public object GetObject() => new();
    }

    public class ListenerConfiguration
    {
        public ListeningFactory Factory() => new();
    }

    public class NeedsListener
    {
        [Autowired]
        public ListenerWithConstructor Listener { get; set; }
    }

    public class ListenerWithConstructor(NeedsListener needsListener) : Listener
    {
        public NeedsListener NeedsListener => needsListener;
    }

    public class ObjectRecorder : IObjectPostProcessor
    {
        public List<string> Seen { get; } = [];

        public object PostProcessBeforeInitialization(object instance, string name) => instance;

        public object PostProcessAfterInitialization(object instance, string objectName)
        {
            Seen.Add(objectName);
            return instance;
        }
    }

    public class FactoryRecorder : IObjectFactoryPostProcessor
    {
        public List<IConfigurableListableObjectFactory> Factories { get; } = [];

        public void PostProcessObjectFactory(IConfigurableListableObjectFactory factory) => Factories.Add(factory);
    }

    public class PriorityFactoryRecorder : FactoryRecorder, Core.IPriorityOrdered
    {
        public int Order => 0;
    }

    public class RegistryRecorder : FactoryRecorder, IObjectDefinitionRegistryPostProcessor
    {
        public void PostProcessObjectDefinitionRegistry(IObjectDefinitionRegistry registry)
        {
        }
    }

    public class RegistryAware : IEventRegistryAware
    {
        public IEventRegistry EventRegistry { get; set; }
    }
}
