using NUnit.Framework;
using Spring.Objects.Factory.Config;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// A child factory can use a definition of its parent, to configure an object with it for example. The object of that
/// name is still the parent's.
/// </summary>
[TestFixture]
public sealed class ChildFactoryParentDefinitionTests
{
    [Test]
    public void ChildAnswersWithTheSingletonOfTheParentAfterItConfiguredAnObject()
    {
        DefaultListableObjectFactory parent = ParentWithService();
        var child = new DefaultListableObjectFactory(parent);
        var target = new Versioned();

        child.ConfigureObject(target, "service");

        Assert.That(target.Version, Is.EqualTo(1));
        Assert.That(child.GetObject("service"), Is.SameAs(parent.GetObject("service")));
    }

    [Test]
    public void ChildKeepsTheSingletonOfTheParentAfterItAppliedPropertyValues()
    {
        DefaultListableObjectFactory parent = ParentWithService();
        var child = new DefaultListableObjectFactory(parent);
        object before = child.GetObject("service");
        var target = new Versioned();

        child.ApplyObjectPropertyValues(target, "service");

        Assert.That(target.Version, Is.EqualTo(1));
        Assert.That(child.GetObject("service"), Is.SameAs(before));
    }

    [Test]
    public void ChildFollowsAReplacementInTheParent()
    {
        DefaultListableObjectFactory parent = ParentWithService();
        var child = new DefaultListableObjectFactory(parent);
        child.ConfigureObject(new Versioned(), "service");
        child.GetObject("service");

        parent.RegisterObjectDefinition("service", Version(2));
        var target = new Versioned();
        child.ConfigureObject(target, "service");

        Assert.That(target.Version, Is.EqualTo(2));
        Assert.That(child.GetObject("service"), Is.SameAs(parent.GetObject("service")));
        Assert.That(((Versioned) child.GetObject("service")).Version, Is.EqualTo(2));
    }

    [Test]
    public void ChildAnswersWithTheSingletonOfTheParentAfterItConfiguredAnObjectUnderAnAlias()
    {
        DefaultListableObjectFactory parent = ParentWithService();
        parent.RegisterAlias("service", "other");
        var child = new DefaultListableObjectFactory(parent);

        child.ConfigureObject(new Versioned(), "other");

        Assert.That(child.GetObject("other"), Is.SameAs(parent.GetObject("service")));
        Assert.That(child.GetObject("service"), Is.SameAs(parent.GetObject("service")));

        parent.RegisterObjectDefinition("service", Version(2));
        var target = new Versioned();
        child.ConfigureObject(target, "other");

        Assert.That(target.Version, Is.EqualTo(2));
        Assert.That(child.GetObject("other"), Is.SameAs(parent.GetObject("service")));
    }

    [Test]
    public void ChildAnswersWithTheFactoryObjectOfTheParentAndItsProduct()
    {
        var parent = new DefaultListableObjectFactory();
        parent.RegisterObjectDefinition("made", new RootObjectDefinition(typeof(VersionedFactory)));
        var child = new DefaultListableObjectFactory(parent);

        child.ConfigureObject(new VersionedFactory(), "made");

        Assert.That(child.GetObject("&made"), Is.SameAs(parent.GetObject("&made")));
        Assert.That(child.GetObject("made"), Is.SameAs(parent.GetObject("made")));
    }

    [Test]
    public void ReferencesAreStillResolvedByTheFactoryThatConfigures()
    {
        DefaultListableObjectFactory parent = ParentWithService();
        var holder = new RootObjectDefinition(typeof(Holder)) { IsSingleton = false };
        holder.PropertyValues.Add("Other", new RuntimeObjectReference("service"));
        parent.RegisterObjectDefinition("holder", holder);
        var child = new DefaultListableObjectFactory(parent);
        child.RegisterObjectDefinition("service", Version(3));
        var target = new Holder();

        child.ConfigureObject(target, "holder");

        Assert.That(target.Other, Is.SameAs(child.GetObject("service")));
        Assert.That(((Holder) child.GetObject("holder")).Other, Is.SameAs(parent.GetObject("service")));
    }

    /// <summary>
    /// As a web folder can override a base page of the root.
    /// </summary>
    [Test]
    public void ChildConfiguresWithItsOwnDefinitionOfWhatADefinitionOfTheParentInheritsFrom()
    {
        var parent = new DefaultListableObjectFactory();
        parent.RegisterObjectDefinition("base", Version(1));
        parent.RegisterObjectDefinition("page", new ChildObjectDefinition("base") { IsSingleton = false });
        var child = new DefaultListableObjectFactory(parent);
        child.RegisterObjectDefinition("base", Version(2));
        var target = new Versioned();

        child.ConfigureObject(target, "page");

        Assert.That(target.Version, Is.EqualTo(2));
        // the object of the name is the parent's
        Assert.That(((Versioned) child.GetObject("page")).Version, Is.EqualTo(1));
    }

    /// <summary>
    /// A factory keeps the merged definition of what it has been asked for, also when it reads it for its type only.
    /// A frozen one does that with every name.
    /// </summary>
    [Test]
    public void ChildKeepsAnsweringWithTheSingletonOfTheParentAfterItLookedForObjectsOfAType([Values] bool frozen)
    {
        DefaultListableObjectFactory parent = ParentWithService();
        var child = new DefaultListableObjectFactory(parent);
        if (frozen)
        {
            child.FreezeConfiguration();
        }

        object service = child.GetObject("service");

        Assert.That(child.GetObjectNamesForType(typeof(Versioned)), Does.Contain("service"));

        Assert.That(child.GetObject("service"), Is.SameAs(service));
    }

    [Test]
    public void ParentThatIsNoObjectFactoryOfSpringStillGivesNoDefinition()
    {
        var parent = new StaticListableObjectFactory();
        var service = new Versioned();
        parent.AddObject("service", service);
        var child = new DefaultListableObjectFactory(parent);
        var target = new Versioned();

        child.ConfigureObject(target, "service");

        Assert.That(target.Version, Is.Zero);
    }

    private static DefaultListableObjectFactory ParentWithService()
    {
        var parent = new DefaultListableObjectFactory();
        parent.RegisterObjectDefinition("service", Version(1));
        return parent;
    }

    private static RootObjectDefinition Version(int version, bool singleton = true)
    {
        var definition = new RootObjectDefinition(typeof(Versioned)) { IsSingleton = singleton };
        definition.PropertyValues.Add("Version", version);
        return definition;
    }

    public sealed class Versioned
    {
        public int Version { get; set; }
    }

    public sealed class Holder
    {
        public object Other { get; set; }
    }

    public sealed class VersionedFactory : IFactoryObject
    {
        private readonly Versioned _product = new Versioned();

        public object GetObject() => _product;

        public Type ObjectType => typeof(Versioned);

        public bool IsSingleton => true;
    }
}
