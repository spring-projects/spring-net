using AopAlliance.Aop;
using NUnit.Framework;
using Spring.Aop.Support;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework;

/// <summary>
/// A prototype <see cref="ProxyFactoryObject"/> with a prototype in IntroductionNames gives each proxy a mixin of
/// its own.
/// </summary>
[TestFixture]
public class PrototypeIntroductionTests
{
    public interface ICounter
    {
        int Count();
    }

    public class Counter : ICounter, IAdvice
    {
        private int _count;

        public int Count() => ++_count;
    }

    public class SharedCounter : ICounter, IAdvice
    {
        public int Count() => -1;
    }

    public class CounterAdvisor : DefaultIntroductionAdvisor
    {
        public CounterAdvisor() : base(new Counter(), typeof(ICounter))
        {
        }
    }

    public class Plain
    {
    }

    [Test]
    public void EachProxyGetsAMixinOfItsOwn([Values("counter", "advisor")] string name, [Values] bool frozen)
    {
        ProxyFactoryObject factory = PrototypeOf(name);
        factory.IsFrozen = frozen;

        ICounter first = (ICounter) factory.GetObject();
        first.Count();
        ICounter second = (ICounter) factory.GetObject();

        Assert.That(second.Count(), Is.EqualTo(1));
        Assert.That(first.Count(), Is.EqualTo(2));
        Assert.That(((IAdvised) second).IsFrozen, Is.EqualTo(frozen));
    }

    // the last introduction of the list that names an interface answers it
    [Test]
    public void ASingletonIsSharedAndTheListKeepsItsOrder([Values] bool prototypeLast)
    {
        ProxyFactoryObject factory = prototypeLast ? PrototypeOf("shared", "counter") : PrototypeOf("counter", "shared");

        object first = factory.GetObject();
        object second = factory.GetObject();

        Assert.That(((ICounter) second).Count(), Is.EqualTo(prototypeLast ? 1 : -1));

        IList<IIntroductionAdvisor> ofFirst = ((IAdvised) first).Introductions;
        IList<IIntroductionAdvisor> ofSecond = ((IAdvised) second).Introductions;
        int shared = prototypeLast ? 0 : 1;
        Assert.That(ofSecond, Has.Count.EqualTo(2));
        Assert.That(ofSecond[shared].Advice, Is.InstanceOf<SharedCounter>().And.SameAs(ofFirst[shared].Advice));
        Assert.That(ofSecond[1 - shared].Advice, Is.InstanceOf<Counter>().And.Not.SameAs(ofFirst[1 - shared].Advice));
    }

    [Test]
    public void ALaterProxyFollowsARemovedIntroduction()
    {
        ProxyFactoryObject factory = PrototypeOf("counter");
        object before = factory.GetObject();

        factory.RemoveIntroduction(0);

        Assert.That(factory.GetObject(), Is.Not.InstanceOf<ICounter>());
        Assert.That(before, Is.InstanceOf<ICounter>());
    }

    private static ProxyFactoryObject PrototypeOf(params string[] introductionNames)
    {
        DefaultListableObjectFactory objects = new();
        objects.RegisterObjectDefinition("counter", new RootObjectDefinition(typeof(Counter), false));
        objects.RegisterObjectDefinition("advisor", new RootObjectDefinition(typeof(CounterAdvisor), false));
        objects.RegisterObjectDefinition("shared", new RootObjectDefinition(typeof(SharedCounter), true));

        return new ProxyFactoryObject
        {
            ObjectFactory = objects,
            Target = new Plain(),
            IsSingleton = false,
            IntroductionNames = introductionNames
        };
    }
}
