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

using System.Threading;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Context.Attributes;

/// <summary>
/// Calls of [ObjectDef] methods while another thread creates the object.
/// </summary>
[TestFixture]
public class ConfigurationClassThreadingTests
{
    [Test]
    public void EveryThreadGetsTheSameLazySingleton()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(SlowConfiguration));
        SlowConfiguration.Reset(failFirst: false);

        TestThread creator = TestThread.Start(() => context.GetObject("Slow"));
        Assert.That(SlowConfiguration.Started.Wait(TestThread.Limit), Is.True);
        TestThread other = TestThread.Start(() => ((User) context.GetObject("User")).Dependency);
        TestThread creatorOfAnotherSingleton = TestThread.Start(() => ((User) context.GetObject("LazyUser")).Dependency);

        // Without the container's singleton, both would end now, with objects of their own.
        other.AssertBlocks();
        creatorOfAnotherSingleton.AssertBlocks();
        SlowConfiguration.Continue.Set();

        object created = creator.GetResult();
        Assert.That(other.GetResult(), Is.SameAs(created));
        Assert.That(creatorOfAnotherSingleton.GetResult(), Is.SameAs(created));
        Assert.That(SlowConfiguration.Created, Is.EqualTo(1));
    }

    [Test]
    public void ThreadThatWaitedCreatesTheObjectWhenTheOtherOneFailed()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(SlowConfiguration));
        SlowConfiguration.Reset(failFirst: true);

        TestThread creator = TestThread.Start(() => context.GetObject("Slow"));
        Assert.That(SlowConfiguration.Started.Wait(TestThread.Limit), Is.True);
        TestThread other = TestThread.Start(() => ((User) context.GetObject("User")).Dependency);

        other.AssertBlocks();
        SlowConfiguration.Continue.Set();

        Assert.That(creator.GetException(), Is.InstanceOf<ObjectCreationException>());
        Assert.That(other.GetResult(), Is.SameAs(context.GetObject("Slow")));
        Assert.That(SlowConfiguration.Created, Is.EqualTo(2));
    }

    /// <summary>
    /// One thread has the lock of First and waits for Second in the container, where it can't give up. The other one
    /// has the lock of Second and calls First().
    /// </summary>
    [Test]
    public void SingletonsThatNeedEachOtherThroughAnInjectedProperty()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(InjectedCircleConfiguration));
        InjectedCircleConfiguration.Reset();

        TestThread first = TestThread.Start(() => context.GetObject("First"));
        TestThread second = TestThread.Start(() => context.GetObject("Second"));

        object firstObject = first.GetResult();
        object secondObject = second.GetResult();
        Assert.That(((First) firstObject).Second, Is.SameAs(secondObject));
        Assert.That(((Second) secondObject).First, Is.InstanceOf<First>());
    }

    /// <summary>
    /// Both threads wait in a call of the other method.
    /// </summary>
    [Test]
    public void SingletonsWhoseMethodsCallEachOther()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(CallCircleConfiguration));
        CallCircleConfiguration.Reset();

        TestThread first = TestThread.Start(() => context.GetObject("First"));
        TestThread second = TestThread.Start(() => context.GetObject("Second"));

        object firstObject = first.GetResult();
        object secondObject = second.GetResult();
        Assert.That(((User) firstObject).Dependency, Is.InstanceOf<User>());
        Assert.That(((User) secondObject).Dependency, Is.InstanceOf<User>());
    }

    /// <summary>
    /// What a factory object makes is created under a lock of its own.
    /// </summary>
    [Test]
    public void SingletonAndFactoryObjectThatNeedEachOther()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryCircleConfiguration));
        FactoryCircleConfiguration.Reset(context);

        TestThread single = TestThread.Start(() => context.GetObject("Single"));
        TestThread made = TestThread.Start(() => context.GetObject("Made"));

        object singleObject = single.GetResult();
        object madeObject = made.GetResult();
        Assert.That(((User) singleObject).Dependency, Is.SameAs(madeObject));
    }

    /// <summary>
    /// The disposal calls the method of an object whose creator still needs something from the container.
    /// </summary>
    [Test]
    public void DisposeThatCallsAMethodWhileAnotherThreadCreatesTheObject()
    {
        CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(DisposalConfiguration));
        DisposalConfiguration.Reset((AbstractObjectFactory) context.ObjectFactory);

        TestThread creator = TestThread.Start(() => context.GetObject("Names"));
        Assert.That(DisposalConfiguration.Started.Wait(TestThread.Limit), Is.True);
        TestThread disposal = TestThread.Start(() =>
        {
            context.Dispose();
            return null;
        });
        disposal.AssertBlocks();
        DisposalConfiguration.Continue.Set();

        object names = creator.GetResult();
        disposal.GetResult();
        Assert.That(DisposalConfiguration.Used, Is.SameAs(names));
    }

    /// <summary>
    /// The disposal calls the method while it has the lock under which objects are destroyed. The creator of the object
    /// needs that lock too, for the singleton of a definition that it replaces.
    /// </summary>
    [Test]
    public void DisposeThatCallsAMethodWhileTheCreatorDestroysAnObject()
    {
        CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(ReplacingConfiguration));
        var factory = (DefaultListableObjectFactory) context.ObjectFactory;
        factory.RegisterObjectDefinition("replaced", new RootObjectDefinition(typeof(object)));
        ReplacingConfiguration.Reset(factory);

        TestThread creator = TestThread.Start(() => context.GetObject("Replacer"));
        Assert.That(ReplacingConfiguration.Started.Wait(TestThread.Limit), Is.True);
        TestThread disposal = TestThread.Start(() =>
        {
            context.Dispose();
            return null;
        });
        disposal.AssertBlocks();
        ReplacingConfiguration.Continue.Set();

        disposal.GetResult();
        object created = creator.GetResult();
        Assert.That(ReplacingConfiguration.Used, Is.InstanceOf<User>().And.Not.SameAs(created));
    }

    [TestCase("Prototype")]
    [TestCase("prototypeAlias")]
    public void PrototypeIsCreatedOnce(string name)
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(PrototypeConfiguration));
        PrototypeConfiguration.Created = 0;

        var prototype = (Initialized) context.GetObject(name);

        Assert.That(PrototypeConfiguration.Created, Is.EqualTo(1));
        Assert.That(prototype.Initializations, Is.EqualTo(1));
    }

    /// <summary>
    /// Lets two threads meet once, each in the creation of its object.
    /// </summary>
    private sealed class Meeting
    {
        private readonly CountdownEvent _missing = new(2);

        public void Join()
        {
            if (!_missing.IsSet)
            {
                _missing.Signal();
                if (!_missing.Wait(TestThread.Limit))
                {
                    throw new TimeoutException("The other thread didn't come.");
                }
            }
        }
    }

    public class User(object dependency)
    {
        public object Dependency => dependency;
    }

    public class Slow;

    [Configuration]
    public abstract class SlowConfiguration
    {
        private static bool s_fail;
        private static int s_created;

        public static ManualResetEventSlim Started { get; private set; }

        public static ManualResetEventSlim Continue { get; private set; }

        public static int Created => s_created;

        public static void Reset(bool failFirst)
        {
            Started = new ManualResetEventSlim();
            Continue = new ManualResetEventSlim();
            s_created = 0;
            s_fail = failFirst;
        }

        [ObjectDef, Lazy]
        public virtual Slow Slow()
        {
            if (Interlocked.Increment(ref s_created) == 1)
            {
                Started.Set();
                Continue.Wait(TestThread.Limit);
                if (s_fail)
                {
                    throw new InvalidOperationException("first");
                }
            }

            return new Slow();
        }

        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual User User() => new(Slow());

        [ObjectDef, Lazy]
        public virtual User LazyUser() => new(Slow());
    }

    public class First
    {
        [Autowired]
        public Second Second { get; set; }
    }

    public class Second(First first)
    {
        public First First => first;
    }

    [Configuration]
    public abstract class InjectedCircleConfiguration
    {
        private static Meeting s_meeting;

        public static void Reset() => s_meeting = new Meeting();

        [ObjectDef, Lazy]
        public virtual First First()
        {
            s_meeting.Join();
            return new First();
        }

        [ObjectDef, Lazy]
        public virtual Second Second()
        {
            s_meeting.Join();
            return new Second(First());
        }
    }

    [Configuration]
    public abstract class CallCircleConfiguration
    {
        [ThreadStatic] private static bool t_called;
        private static Meeting s_meeting;

        public static void Reset() => s_meeting = new Meeting();

        [ObjectDef, Lazy]
        public virtual User First() => new(CallOnce(Second));

        [ObjectDef, Lazy]
        public virtual User Second() => new(CallOnce(First));

        // Ends the circle, which would go on for ever on one thread too.
        private static object CallOnce(Func<object> method)
        {
            if (t_called)
            {
                return null;
            }

            t_called = true;
            s_meeting.Join();
            return method();
        }
    }

    public class DelegatingFactory(Func<object> create) : IFactoryObject
    {
        public object GetObject() => create();

        public Type ObjectType => typeof(List<object>);

        public bool IsSingleton => true;
    }

    [Configuration]
    public abstract class FactoryCircleConfiguration
    {
        private static Meeting s_meeting;
        private static IApplicationContext s_context;

        public static void Reset(IApplicationContext context)
        {
            s_context = context;
            s_meeting = new Meeting();
        }

        [ObjectDef, Lazy]
        public virtual User Single()
        {
            // The factory object calls this method itself when it can't wait.
            if (Monitor.IsEntered(s_meeting))
            {
                return new User(null);
            }

            s_meeting.Join();
            return new User(s_context.GetObject("Made"));
        }

        [ObjectDef, Lazy]
        public virtual DelegatingFactory Made() => new(() =>
        {
            s_meeting.Join();
            lock (s_meeting)
            {
                return new List<object> { Single() };
            }
        });
    }

    public class Disposable(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }

    [Configuration]
    public abstract class DisposalConfiguration
    {
        private static AbstractObjectFactory s_factory;

        public static ManualResetEventSlim Started { get; private set; }

        public static ManualResetEventSlim Continue { get; private set; }

        public static object Used { get; private set; }

        public static void Reset(AbstractObjectFactory factory)
        {
            s_factory = factory;
            Started = new ManualResetEventSlim();
            Continue = new ManualResetEventSlim();
            Used = null;
        }

        [ObjectDef]
        public virtual Disposable Disposable() => new(() => Used = Names());

        [ObjectDef, Lazy]
        public virtual List<string> Names()
        {
            Started.Set();
            Continue.Wait(TestThread.Limit);
            return new List<string>(s_factory.SingletonNames);
        }
    }

    [Configuration]
    public abstract class ReplacingConfiguration
    {
        private static DefaultListableObjectFactory s_factory;
        private static int s_calls;

        public static ManualResetEventSlim Started { get; private set; }

        public static ManualResetEventSlim Continue { get; private set; }

        public static object Used { get; private set; }

        public static void Reset(DefaultListableObjectFactory factory)
        {
            s_factory = factory;
            s_calls = 0;
            Started = new ManualResetEventSlim();
            Continue = new ManualResetEventSlim();
            Used = null;
        }

        [ObjectDef]
        public virtual Disposable Caller() => new(() => Used = Replacer());

        [ObjectDef, Lazy]
        public virtual User Replacer()
        {
            // The disposal runs this method itself when it can't wait.
            if (Interlocked.Increment(ref s_calls) == 1)
            {
                Started.Set();
                Continue.Wait(TestThread.Limit);
                s_factory.RegisterObjectDefinition("replaced", new RootObjectDefinition(typeof(object)));
            }

            return new User(null);
        }
    }

    public class Initialized : IInitializingObject
    {
        public int Initializations { get; private set; }

        public void AfterPropertiesSet() => Initializations++;
    }

    [Configuration]
    public abstract class PrototypeConfiguration
    {
        public static int Created { get; set; }

        [ObjectDef(Names = "prototypeAlias"), Scope(ObjectScope.Prototype)]
        public virtual Initialized Prototype()
        {
            Created++;
            return new Initialized();
        }
    }
}
