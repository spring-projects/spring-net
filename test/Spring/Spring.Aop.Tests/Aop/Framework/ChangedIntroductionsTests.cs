using AopAlliance.Aop;
using FakeItEasy;
using NUnit.Framework;
using Spring.Aop.Support;
using Spring.Aop.Target;

namespace Spring.Aop.Framework;

/// <summary>
/// A proxy that a factory makes after its introductions changed follows the change. One that it made before doesn't.
/// </summary>
[TestFixture]
public class ChangedIntroductionsTests
{
    public interface IFoo
    {
        string Foo();
    }

    public interface IBar
    {
        string Bar();
    }

    public interface IKept
    {
        string Kept();
    }

    public class Plain : IKept
    {
        public string Kept() => "kept";
    }

    // an interface that no introduction names, so that the factory keeps to the interfaces it has
    public class Target : Plain, IFoo
    {
        public string Foo() => "target";
    }

    public class OnlyFoo : IFoo
    {
        public string Foo() => "target";
    }

    public class First : IFoo, IAdvice
    {
        public string Foo() => "first";
    }

    public class Second : IFoo, IAdvice
    {
        public string Foo() => "second";
    }

    public class Other : IBar, IAdvice
    {
        public string Bar() => "other";
    }

    public class Both : IFoo, IBar, IAdvice
    {
        public string Foo() => "both";
        public string Bar() => "both";
    }

    [Test]
    public void AnAddedIntroductionAnswersAnInterfaceOfTheTarget()
    {
        ProxyFactory factory = new(new Target());
        IFoo before = (IFoo) factory.GetProxy();

        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("first"));
        Assert.That(before.Foo(), Is.EqualTo("target"));
    }

    [Test]
    public void AnAddedIntroductionAnswersAnInterfaceThatAnotherAnswered()
    {
        ProxyFactory factory = FactoryOf(new First());
        IFoo before = (IFoo) factory.GetProxy();

        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Second()));

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("second"));
        Assert.That(before.Foo(), Is.EqualTo("first"));
    }

    // AddIntroduction replaces an introduction whose mixin is of the same type
    [Test]
    public void AnIntroductionThatReplacesOneOfItsKindLeavesNothingBehind()
    {
        ProxyFactory factory = FactoryOf(new Both());
        IBar before = (IBar) factory.GetProxy();

        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IFoo)));
        object after = factory.GetProxy();

        Assert.That(((IFoo) after).Foo(), Is.EqualTo("both"));
        Assert.That(after, Is.Not.InstanceOf<IBar>());
        Assert.That(before.Bar(), Is.EqualTo("both"));
    }

    // the replaced one must not leave its interface behind, on the way to no introduction
    [Test]
    public void AnInterfaceThatOnlyTheReplacedIntroductionNamedLeavesTheProxy()
    {
        ProxyFactory factory = new(new Plain());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IFoo)));
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IBar)));

        object proxy = factory.GetProxy();

        Assert.That(((IBar) proxy).Bar(), Is.EqualTo("both"));
        Assert.That(proxy, Is.Not.InstanceOf<IFoo>());
    }

    [Test]
    public void TheTargetAnswersAgainWhatAReplacedIntroductionTookFromIt()
    {
        ProxyFactory factory = new(new Target());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IFoo)));
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IBar)));

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("target"));
    }

    // where the type of the target source doesn't show the interface, naming it says that the target has it
    [Test]
    public void TheTargetAnswersAgainWhatARemovedIntroductionTookFromIt([Values] bool named)
    {
        ProxyFactory factory = named
            ? new ProxyFactory(typeof(IFoo), new SingletonTargetSource(new Target(), typeof(Plain)))
            : new ProxyFactory(new Target());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));

        factory.RemoveIntroduction(0);
        object proxy = factory.GetProxy();

        Assert.That(proxy, Is.InstanceOf<IFoo>());
        Assert.That(((IFoo) proxy).Foo(), Is.EqualTo("target"));
    }

    [Test]
    public void AReplacementBringsItsInterfacesAndTakesThoseOfTheOldOne()
    {
        ProxyFactory factory = FactoryOf(new First());
        IFoo before = (IFoo) factory.GetProxy();

        factory.ReplaceIntroduction(0, new DefaultIntroductionAdvisor(new Other()));
        object after = factory.GetProxy();

        Assert.That(after, Is.InstanceOf<IBar>());
        Assert.That(((IBar) after).Bar(), Is.EqualTo("other"));
        Assert.That(after, Is.Not.InstanceOf<IFoo>());
        Assert.That(before.Foo(), Is.EqualTo("first"));
    }

    [Test]
    public void AReplacementAnswersTheInterfacesOfTheOldOne()
    {
        ProxyFactory factory = FactoryOf(new First());

        factory.ReplaceIntroduction(0, new DefaultIntroductionAdvisor(new Second()));

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("second"));
    }

    [Test]
    public void AnInterfaceStaysWhileAnotherIntroductionNamesIt([Values(0, 1)] int removed)
    {
        ProxyFactory factory = FactoryOf(new First(), new Second());
        IFoo before = (IFoo) factory.GetProxy();

        factory.RemoveIntroduction(removed);
        object after = factory.GetProxy();

        Assert.That(after, Is.InstanceOf<IFoo>());
        Assert.That(((IFoo) after).Foo(), Is.EqualTo(removed == 0 ? "second" : "first"));
        Assert.That(before.Foo(), Is.EqualTo("second"));
    }

    [Test]
    public void ASingletonOfAFactoryObjectIsMadeAnewForAnAddedIntroduction()
    {
        ProxyFactoryObject factory = new() { Target = new Plain() };
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));
        IFoo before = (IFoo) factory.GetObject();

        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Second()));

        Assert.That(((IFoo) factory.GetObject()).Foo(), Is.EqualTo("second"));
        Assert.That(before.Foo(), Is.EqualTo("first"));
    }

    // AddIntroduction replaces the first one of the two, which the order of the list puts before the second
    [Test]
    public void TheLastIntroductionOfTheListAnswersAfterAnEarlierOneWasReplaced()
    {
        ProxyFactory factory = FactoryOf(new First(), new Second());

        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("second"));
    }

    // nothing was named or detected yet, so the interfaces are still to be detected from the target
    [Test]
    public void TheOtherInterfacesOfTheTargetAreStillDetected([Values] bool replace)
    {
        ProxyFactory factory = new() { Target = new Target() };
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));
        if (replace)
        {
            factory.ReplaceIntroduction(0, new DefaultIntroductionAdvisor(new Other()));
        }
        else
        {
            factory.RemoveIntroduction(0);
        }

        object proxy = factory.GetProxy();

        Assert.That(proxy, Is.InstanceOf<IKept>());
        Assert.That(((IFoo) proxy).Foo(), Is.EqualTo("target"));
    }

    [Test]
    public void AnInterfaceThatTheCallerLeftOutDoesNotStay()
    {
        ProxyFactory factory = new(typeof(IKept), new SingletonTargetSource(new Target()));
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));

        factory.RemoveIntroduction(0);

        Assert.That(factory.GetProxy(), Is.Not.InstanceOf<IFoo>());
    }

    // the order in which AbstractAutoProxyCreator configures a factory
    [Test]
    public void TheTargetAnswersAgainWhereItIsSetLast()
    {
        ProxyFactory factory = new() { Interfaces = new[] { typeof(IKept), typeof(IFoo) } };
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IFoo)));
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new Both(), typeof(IBar)));
        factory.Target = new Target();

        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("target"));
    }

    [Test]
    public void ARemovalIsReportedOnceWithTheFinishedInterfaces()
    {
        ProxyFactory factory = FactoryOf(new Both());
        // listeners hear of changes from the first proxy on
        factory.GetProxy();
        List<IList<Type>> reported = [];
        IAdvisedSupportListener listener = A.Fake<IAdvisedSupportListener>();
        A.CallTo(() => listener.InterfacesChanged(factory)).Invokes(() => reported.Add(factory.Interfaces));
        factory.AddListener(listener);

        factory.RemoveIntroduction(0);

        Assert.That(reported, Has.Count.EqualTo(1));
        Assert.That(reported[0], Is.EquivalentTo(new[] { typeof(IKept) }));
    }

    [Test]
    public void AnIntroductionAddedAtAnIndexMovesTheLaterOnes()
    {
        ProxyFactory factory = FactoryOf(new First());
        IIntroductionAdvisor first = factory.Introductions[0];
        DefaultIntroductionAdvisor second = new(new Second());

        factory.AddIntroduction(0, second);

        Assert.That(factory.Introductions, Is.EqualTo(new[] { second, first }));
        // the last one of the list that names an interface answers it
        Assert.That(((IFoo) factory.GetProxy()).Foo(), Is.EqualTo("first"));
    }

    [Test]
    public void AnIndexOutOfRangeIsRefused([Values(-1, 2)] int index)
    {
        ProxyFactory factory = FactoryOf(new First());

        Assert.That(
            () => factory.AddIntroduction(index, new DefaultIntroductionAdvisor(new Other())),
            Throws.TypeOf<ArgumentOutOfRangeException>());

        Assert.That(factory.Introductions, Has.Count.EqualTo(1));
        Assert.That(factory.GetProxy(), Is.Not.InstanceOf<IBar>());
    }

    // only AddIntroduction without an index replaces by the type of the mixin, so a copy must not use it
    [Test]
    public void APrototypeKeepsIntroductionsOfTheSameKind()
    {
        ProxyFactoryObject factory = new() { Target = new Plain(), IsSingleton = false };
        factory.AddIntroduction(0, new DefaultIntroductionAdvisor(new Both(), typeof(IFoo)));
        factory.AddIntroduction(1, new DefaultIntroductionAdvisor(new Both(), typeof(IBar)));

        object proxy = factory.GetObject();

        Assert.That(proxy, Is.InstanceOf<IFoo>());
        Assert.That(proxy, Is.InstanceOf<IBar>());
    }

    [Test]
    public void AFrozenConfigurationRefusesAReplacement()
    {
        ProxyFactory factory = FactoryOf(new First());
        IIntroductionAdvisor first = factory.Introductions[0];
        factory.IsFrozen = true;

        Assert.That(
            () => factory.ReplaceIntroduction(0, new DefaultIntroductionAdvisor(new Other())),
            Throws.TypeOf<AopConfigException>());

        Assert.That(factory.Introductions, Is.EqualTo(new[] { first }));
    }

    public enum Change
    {
        Add,
        Remove,
        Replace
    }

    // ProxyFactoryObject.GetObject freezes while it holds the lock that a change waits for
    [Test]
    public void AConfigurationThatWasFrozenWhileAChangeWaitedStaysAsItIs([Values] Change kind)
    {
        ProxyFactory factory = FactoryOf(new First());
        Exception refusal = null;
        Thread change = new(() =>
        {
            try
            {
                if (kind == Change.Add)
                {
                    factory.AddIntroduction(1, new DefaultIntroductionAdvisor(new Other()));
                }
                else if (kind == Change.Remove)
                {
                    factory.RemoveIntroduction(0);
                }
                else
                {
                    factory.ReplaceIntroduction(0, new DefaultIntroductionAdvisor(new Other()));
                }
            }
            catch (Exception ex)
            {
                refusal = ex;
            }
        });

        lock (factory.SyncRoot)
        {
            change.Start();
            Assert.That(SpinWait.SpinUntil(() => (change.ThreadState & ThreadState.WaitSleepJoin) != 0, 10_000), Is.True);
            factory.IsFrozen = true;
        }

        change.Join();
        object proxy = factory.GetProxy();

        Assert.That(refusal, Is.InstanceOf<AopConfigException>());
        Assert.That(factory.Introductions, Has.Count.EqualTo(1));
        Assert.That(proxy, Is.InstanceOf<IFoo>());
        Assert.That(proxy, Is.Not.InstanceOf<IBar>());
    }

    [Test]
    public void TheInterfacesOfAChangedTargetAreDetected()
    {
        ProxyFactory factory = new(new OnlyFoo());
        factory.AddIntroduction(new DefaultIntroductionAdvisor(new First()));
        factory.Target = new Plain();

        factory.RemoveIntroduction(0);
        object proxy = factory.GetProxy();

        Assert.That(proxy, Is.InstanceOf<IKept>());
        Assert.That(proxy, Is.Not.InstanceOf<IFoo>());
    }

    private static ProxyFactory FactoryOf(params IAdvice[] mixins)
    {
        ProxyFactory factory = new(new Plain());
        foreach (IAdvice mixin in mixins)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor(mixin));
        }

        return factory;
    }
}
