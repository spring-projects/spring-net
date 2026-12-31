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

using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Several threads that use the singletons of one factory.
/// </summary>
[TestFixture]
public class SingletonCacheThreadingTests
{
    [Test]
    public void DifferentSingletonsCreatedByManyThreads([Values] bool withAutowiring)
    {
        const int threadCount = 8;
        const int perThread = 100;

        for (int round = 0; round < 20; round++)
        {
            using var factory = new DefaultListableObjectFactory();
            if (withAutowiring)
            {
                factory.AddObjectPostProcessor(new AutowiredAttributeObjectPostProcessor { ObjectFactory = factory });
            }

            for (int i = 0; i < threadCount * perThread; i++)
            {
                factory.RegisterObjectDefinition("object" + i, new RootObjectDefinition(typeof(object)));
            }

            using var start = new Barrier(threadCount);
            TestThread[] threads = Enumerable.Range(0, threadCount).Select(thread => TestThread.Start(() =>
            {
                start.SignalAndWait();
                var created = new Dictionary<string, object>();
                for (int i = thread * perThread; i < (thread + 1) * perThread; i++)
                {
                    created["object" + i] = factory.GetObject("object" + i);
                    _ = factory.SingletonCount + factory.GetSingletonNames().Count;
                }

                return created;
            })).ToArray();

            var all = threads.SelectMany(thread => (Dictionary<string, object>) thread.GetResult()).ToList();
            string[] names = all.Select(entry => entry.Key).ToArray();

            Assert.That(factory.SingletonNames, Is.EquivalentTo(names));
            Assert.That(factory.GetSingletonNames(), Is.EquivalentTo(names));
            Assert.That(factory.GetSingletonNames(typeof(object)), Is.EquivalentTo(names));
            Assert.That(factory.SingletonCount, Is.EqualTo(names.Length));
            Assert.That(factory.GetSingletonCount(), Is.EqualTo(names.Length));
            foreach (KeyValuePair<string, object> entry in all)
            {
                Assert.That(factory.GetObject(entry.Key), Is.SameAs(entry.Value));
                Assert.That(factory.GetSingleton(entry.Key), Is.SameAs(entry.Value));
                Assert.That(factory.IsCurrentlyInCreation(entry.Key), Is.False);
            }
        }
    }

    /// <summary>
    /// What a factory remembers of its objects is empty until the first one is created, by several threads here.
    /// </summary>
    [Test]
    public void FirstObjectsCreatedBySeveralThreads()
    {
        const int threadCount = 4;

        DefaultListableObjectFactory[] factories = Enumerable.Range(0, 2000).Select(_ =>
        {
            var factory = new DefaultListableObjectFactory();
            factory.AddObjectPostProcessor(new AutowiredAttributeObjectPostProcessor { ObjectFactory = factory });
            for (int i = 0; i < threadCount; i++)
            {
                factory.RegisterObjectDefinition("object" + i, new RootObjectDefinition(typeof(object), false));
            }

            return factory;
        }).ToArray();

        // a round can cost a time slice on a busy computer, so the time decides how many there are
        var time = Stopwatch.StartNew();
        bool enough = false;
        using var start = new Barrier(threadCount, _ => enough = time.Elapsed > TimeSpan.FromSeconds(5));
        TestThread[] threads = Enumerable.Range(0, threadCount).Select(thread => TestThread.Start(() =>
        {
            var failures = new List<Exception>();
            foreach (DefaultListableObjectFactory factory in factories)
            {
                start.SignalAndWait();
                if (enough)
                {
                    break;
                }

                try
                {
                    factory.GetObject("object" + thread);
                }
                catch (Exception ex)
                {
                    failures.Add(ex);
                }
            }

            return failures;
        })).ToArray();

        Assert.That(threads.SelectMany(thread => (List<Exception>) thread.GetResult()), Is.Empty);
    }

    /// <summary>
    /// The creator of an object asks for all names, while the disposal of another object asks for that object.
    /// </summary>
    [Test]
    public void DisposalWaitsForACreationThatNeedsTheNames()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        Register(factory, "lazy", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return factory.SingletonNames.Concat(factory.GetSingletonNames()).ToList();
        });
        object used = null;
        factory.RegisterSingleton("disposed", new Disposable(() => used = factory.GetObject("lazy")));

        TestThread creator = TestThread.Start(() => factory.GetObject("lazy"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        TestThread disposal = TestThread.Start(() =>
        {
            factory.Dispose();
            return null;
        });
        disposal.AssertBlocks();
        goOn.Set();

        object created = creator.GetResult();
        disposal.GetResult();
        Assert.That(used, Is.SameAs(created));
    }

    [Test]
    public void DisposalByTwoThreadsDestroysEachObjectOnce()
    {
        var factory = new DefaultListableObjectFactory();
        int[] disposed = new int[200];
        for (int i = 0; i < disposed.Length; i++)
        {
            int index = i;
            factory.RegisterSingleton("object" + i, new Disposable(() => Interlocked.Increment(ref disposed[index])));
        }

        using var start = new Barrier(2);
        TestThread[] threads = Enumerable.Range(0, 2).Select(_ => TestThread.Start(() =>
        {
            start.SignalAndWait();
            factory.Dispose();
            return null;
        })).ToArray();
        foreach (TestThread thread in threads)
        {
            thread.GetResult();
        }

        Assert.That(disposed, Is.All.EqualTo(1));
        Assert.That(factory.GetSingletonNames(), Is.Empty);
    }

    [Test]
    public void SecondDisposalWaitsForTheFirstOne()
    {
        AssertDisposalWaitsFor(factory => factory.Dispose());
    }

    /// <summary>
    /// A new definition for a name destroys the singleton of that name.
    /// </summary>
    [Test]
    public void DisposalWaitsForAnObjectThatIsReplaced()
    {
        AssertDisposalWaitsFor(factory => factory.RegisterObjectDefinition("user", new RootObjectDefinition(typeof(Node))));
    }

    /// <summary>
    /// The disposal returns while another thread is still creating a singleton, which that thread destroys when it is
    /// made. Before that, the object is in the cache, because of a circle, or it is not there yet.
    /// </summary>
    [Test]
    public void DisposalLeavesASingletonThatAnotherThreadCreatesToThatThread([Values] bool cachedEarly)
    {
        AssertSingletonCreatedByAnotherThread(cachedEarly, factory => factory.Dispose(), disposalsWhenMade: 1);
    }

    /// <summary>
    /// The factory lives on, and the object can be on its way into another one: it stays usable until the factory is
    /// disposed.
    /// </summary>
    [Test]
    public void SingletonWhoseDefinitionAnotherThreadReplacesStaysUsable([Values] bool cachedEarly)
    {
        AssertSingletonCreatedByAnotherThread(cachedEarly,
            factory => factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Node))),
            disposalsWhenMade: 0);
    }

    [Test]
    public void SingletonThatAnotherThreadDestroysWhileItIsCreatedIsNotKept([Values] bool cachedEarly)
    {
        AssertSingletonCreatedByAnotherThread(cachedEarly, factory => factory.Destroy("first"), disposalsWhenMade: 0);
    }

    [Test]
    public void DisposalAndNewDefinitionDuringOneCreationDestroyOnce([Values] bool cachedEarly, [Values] bool disposedFirst)
    {
        AssertSingletonCreatedByAnotherThread(cachedEarly, factory =>
        {
            if (disposedFirst)
            {
                factory.Dispose();
            }

            factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Node)));
            if (!disposedFirst)
            {
                factory.Dispose();
            }
        }, disposalsWhenMade: 1);
    }

    [Test]
    public void SingletonWhoseCreationFailsAfterADisposalIsForgotten()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        Register(factory, "first", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            throw new InvalidOperationException("planned");
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        Assert.That(creator.GetException(), Is.InstanceOf<ObjectCreationException>());

        // the next one of that name is kept
        Register(factory, "first", () => new Tracked { Other = new Node() });
        var first = (Tracked) factory.GetObject("first");
        Assert.That(first.Disposals, Is.Zero);
        Assert.That(factory.GetObject("first"), Is.SameAs(first));

        factory.Dispose();

        Assert.That(first.Disposals, Is.EqualTo(1));
    }

    /// <summary>
    /// The disposal does not know of a singleton whose creation starts after it: the next one destroys it.
    /// </summary>
    [Test]
    public void SingletonCreatedDuringADisposalIsDestroyedByTheNextOne()
    {
        var factory = new DefaultListableObjectFactory();
        using var destroying = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        factory.RegisterSingleton("slow", new Disposable(() =>
        {
            destroying.Set();
            goOn.Wait(TestThread.Limit);
        }));
        factory.RegisterObjectDefinition("late", new RootObjectDefinition(typeof(Tracked)));

        TestThread disposal = DisposeOnItsOwnThread(factory);
        Assert.That(destroying.Wait(TestThread.Limit), Is.True);
        var late = (Tracked) TestThread.Start(() => factory.GetObject("late")).GetResult();
        goOn.Set();
        disposal.GetResult();
        Assert.That(late.Disposals, Is.Zero);

        factory.Dispose();

        Assert.That(late.Disposals, Is.EqualTo(1));
    }

    /// <summary>
    /// The creator destroys what a disposal left to it without waiting for that disposal, which can wait for the creator.
    /// </summary>
    [Test]
    public void CreatorDoesNotWaitForTheDisposalThatLeftTheObjectToIt()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        using var destroying = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        factory.RegisterSingleton("slow", new Disposable(() =>
        {
            destroying.Set();
            release.Wait();
        }));
        factory.RegisterObjectDefinition("first", Referring("second"));
        Register(factory, "second", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node();
        });
        // with an object that depends on it, its destruction destroys that one, too
        factory.RegisterObjectDefinition("dependant", new RootObjectDefinition(typeof(Node)) { DependsOn = new[] { "first" } });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        TestThread disposal = DisposeOnItsOwnThread(factory);
        try
        {
            Assert.That(destroying.Wait(TestThread.Limit), Is.True);
            goOn.Set();

            var first = (Tracked) creator.GetResult();

            Assert.That(first.Disposals, Is.EqualTo(1));
            Assert.That(first.DisposedUnfinished, Is.False);
        }
        finally
        {
            release.Set();
        }

        disposal.GetResult();
    }

    /// <summary>
    /// <see cref="ContextRegistry.Clear"/> disposes under the lock of the registry, which a creation can ask for.
    /// </summary>
    [Test]
    public void ClearingTheRegistryDoesNotWaitForACreationThatAsksTheRegistry()
    {
        ContextRegistry.Clear();
        try
        {
            var context = new GenericApplicationContext();
            context.Refresh();
            var factory = (DefaultListableObjectFactory) context.ObjectFactory;
            using var creating = new ManualResetEventSlim();
            using var goOn = new ManualResetEventSlim();
            factory.RegisterObjectDefinition("first", Referring("second"));
            Register(factory, "second", () =>
            {
                creating.Set();
                goOn.Wait(TestThread.Limit);
                try
                {
                    ContextRegistry.GetContext();
                }
                catch (ApplicationContextException)
                {
                    // there is no context to get once the registry is cleared
                }

                return new Node();
            });
            ContextRegistry.RegisterContext(context);

            TestThread creator = TestThread.Start(() => factory.GetObject("first"));
            Assert.That(creating.Wait(TestThread.Limit), Is.True);
            // destroyed first: lets the creator go on, until it waits for the lock of the registry
            Exception blocked = null;
            bool looked = false;
            factory.RegisterSingleton("gate", new Disposable(() =>
            {
                goOn.Set();
                // the factory only logs what a destruction throws
                try
                {
                    creator.AssertBlocks();
                }
                catch (Exception ex)
                {
                    blocked = ex;
                }

                looked = true;
            }));

            TestThread.Start(() =>
            {
                ContextRegistry.Clear();
                return null;
            }).GetResult();
            var first = (Tracked) creator.GetResult();

            Assert.That(looked, Is.True);
            Assert.That(blocked, Is.Null);
            Assert.That(first.Disposals, Is.EqualTo(1));
            Assert.That(first.DisposedUnfinished, Is.False);
        }
        finally
        {
            ContextRegistry.Clear();
        }
    }

    [Test]
    public void ObjectWhoseOwnCreationDestroysItIsDestroyedOnce([Values] bool replaced)
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("first", Referring("second"));
        Register(factory, "second", () =>
        {
            if (replaced)
            {
                factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Node)));
            }
            else
            {
                factory.Dispose();
            }

            return new Node();
        });

        var first = (Tracked) TestThread.Start(() => factory.GetObject("first")).GetResult();
        // one whose definition is replaced stays usable until the factory is disposed
        Assert.That(first.Disposals, Is.EqualTo(replaced ? 0 : 1));
        Assert.That(first.DisposedUnfinished, Is.False);

        factory.Dispose();

        Assert.That(first.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void SingletonsCreatedWhileTheFactoryIsDisposedAreDestroyedOnceAndWhole()
    {
        for (int round = 0; round < 500; round++)
        {
            var factory = new DefaultListableObjectFactory();
            factory.RegisterObjectDefinition("first", Referring("second"));
            factory.RegisterObjectDefinition("second", new RootObjectDefinition(typeof(Node)));

            using var start = new Barrier(2);
            TestThread creator = TestThread.Start(() =>
            {
                start.SignalAndWait();
                return factory.GetObject("first");
            });
            TestThread disposal = TestThread.Start(() =>
            {
                start.SignalAndWait();
                factory.Dispose();
                return null;
            });

            var first = (Tracked) creator.GetResult();
            disposal.GetResult();
            // for one that the disposal was too early for
            factory.Dispose();

            Assert.That(first.Disposals, Is.EqualTo(1), $"round {round}");
            Assert.That(first.DisposedUnfinished, Is.False, $"round {round}");
        }
    }

    [Test]
    public void ObjectCanDestroyOthersWhileItIsDestroyed()
    {
        var factory = new DefaultListableObjectFactory();
        var disposed = new List<string>();
        foreach (string name in new[] { "kept", "replaced" })
        {
            factory.RegisterSingleton(name, new Disposable(() => disposed.Add(name)));
        }

        factory.RegisterSingleton("user", new Disposable(() =>
        {
            factory.RegisterObjectDefinition("replaced", new RootObjectDefinition(typeof(Node)));
            disposed.Add("user");
            factory.Dispose();
        }));

        TestThread.Start(() =>
        {
            factory.Dispose();
            return null;
        }).GetResult();

        Assert.That(disposed, Is.EqualTo(new[] { "replaced", "user", "kept" }));
    }

    [Test]
    public void DisposalGoesFromTheLastObjectToTheFirst()
    {
        var factory = new DefaultListableObjectFactory();
        var disposed = new List<string>();
        foreach (string name in new[] { "c", "a", "b" })
        {
            Register(factory, name, () => new Disposable(() => disposed.Add(name)));
            factory.GetObject(name);
        }

        factory.Dispose();

        Assert.That(disposed, Is.EqualTo(new[] { "b", "a", "c" }));
    }

    /// <summary>
    /// The object is in the cache before its properties are set, but only for the thread that creates it.
    /// </summary>
    [Test]
    public void OtherThreadsWaitForAnObjectOfACircleUntilItIsFinished()
    {
        using var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        object early = null;
        var definition = new RootObjectDefinition(typeof(Node));
        definition.PropertyValues.Add("Other", new RuntimeObjectReference("second"));
        factory.RegisterObjectDefinition("first", definition);
        Register(factory, "second", () =>
        {
            early = factory.GetObject("first");
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node { Other = early };
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        TestThread[] others =
        {
            TestThread.Start(() => ((Node) factory.GetObject("first")).Other),
            TestThread.Start(() => ((Node) factory.GetSingleton("first")).Other),
            TestThread.Start(() => factory.ContainsSingleton("first"))
        };
        foreach (TestThread other in others)
        {
            other.AssertBlocks();
        }

        goOn.Set();

        var first = (Node) creator.GetResult();
        Assert.That(early, Is.SameAs(first));
        Assert.That(others[0].GetResult(), Is.SameAs(factory.GetObject("second")));
        Assert.That(others[1].GetResult(), Is.SameAs(factory.GetObject("second")));
        Assert.That(others[2].GetResult(), Is.True);
    }

    [Test]
    public void ObjectWhoseCreationFailedIsNotKept()
    {
        using var factory = new DefaultListableObjectFactory();
        bool fail = true;
        var definition = new RootObjectDefinition(typeof(Node));
        definition.PropertyValues.Add("Other", new RuntimeObjectReference("second"));
        factory.RegisterObjectDefinition("first", definition);
        Register(factory, "second", () => fail ? throw new InvalidOperationException("planned") : new Node { Other = factory.GetObject("first") });

        Assert.That(() => factory.GetObject("first"), Throws.InstanceOf<ObjectCreationException>());
        Assert.That(factory.ContainsSingleton("first"), Is.False);
        Assert.That(factory.GetSingleton("first"), Is.Null);

        fail = false;
        Assert.That(((Node) factory.GetObject("first")).Other, Is.SameAs(factory.GetObject("second")));
    }

    [Test]
    public void FactoryThatReplacesWhatItCaches()
    {
        using var factory = new ReplacingObjectFactory();
        factory.RegisterObjectDefinition("created", new RootObjectDefinition(typeof(Node)));

        object created = factory.GetObject("created");
        factory.RegisterSingleton("registered", new Node());

        // what comes from the cache is the replacement
        Assert.That(factory.GetObject("created"), Is.InstanceOf<Replacement>());
        Assert.That(factory.GetSingleton("created"), Is.InstanceOf<Replacement>());
        Assert.That(((Replacement) factory.GetObject("created")).Original, Is.SameAs(created));
        Assert.That(factory.GetObject("registered"), Is.InstanceOf<Replacement>());

        // a later object takes the place of the first one
        object added = new Node();
        factory.Add("registered", added);
        Assert.That(((Replacement) factory.GetObject("registered")).Original, Is.SameAs(added));

        factory.Remove("registered");
        Assert.That(factory.ContainsSingleton("registered"), Is.False);
        Assert.That(factory.GetSingleton("registered"), Is.Null);
    }

    [Test]
    public void FactoryThatLooksElsewhereFirst()
    {
        using var factory = new ScopedObjectFactory();
        factory.RegisterObjectDefinition("node", new RootObjectDefinition(typeof(Node)));
        object own = factory.GetObject("node");

        factory.Scoped = new Node();
        Assert.That(factory.GetObject("node"), Is.SameAs(factory.Scoped));

        factory.Scoped = null;
        Assert.That(factory.GetObject("node"), Is.SameAs(own));
    }

    /// <summary>
    /// Holds the disposal of an object that depends on another one, starts a disposal of the factory, and expects the
    /// second one to wait.
    /// </summary>
    private static void AssertDisposalWaitsFor(Action<DefaultListableObjectFactory> destroyUser)
    {
        var factory = new DefaultListableObjectFactory();
        using var destroying = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var disposed = new List<string>();
        factory.RegisterSingleton("connection", new Disposable(() => disposed.Add("connection")));
        factory.RegisterSingleton("user", new Disposable(() =>
        {
            destroying.Set();
            goOn.Wait(TestThread.Limit);
            disposed.Add("user");
        }));

        TestThread first = TestThread.Start(() =>
        {
            destroyUser(factory);
            return null;
        });
        Assert.That(destroying.Wait(TestThread.Limit), Is.True);
        TestThread second = TestThread.Start(() =>
        {
            factory.Dispose();
            return null;
        });
        second.AssertBlocks();
        goOn.Set();

        first.GetResult();
        second.GetResult();
        Assert.That(disposed, Is.EqualTo(new[] { "user", "connection" }));
    }

    [Test]
    public void WhatIsCreatedAfterADisposalIsNotDestroyedWithWhatItLeft()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        factory.RegisterObjectDefinition("first", Referring("second"));
        Register(factory, "second", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node();
        });
        factory.RegisterObjectDefinition("dependant", new RootObjectDefinition(typeof(Tracked)) { DependsOn = new[] { "first" } });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        // the disposal has removed it
        factory.RegisterSingleton("secondCreator", new Creator(() => new Node()));
        TestThread later = TestThread.Start(() => factory.GetObject("dependant"));
        later.AssertBlocks();
        goOn.Set();

        creator.GetResult();
        var dependant = (Tracked) later.GetResult();

        Assert.That(dependant.Disposals, Is.Zero);
        Assert.That(factory.GetObject("dependant"), Is.SameAs(dependant));
    }

    /// <summary>
    /// The dependant is made after the disposal, by the thread that creates what it depends on.
    /// </summary>
    [Test]
    public void WhatDependsOnAnObjectLeftToItsCreatorIsDestroyedBeforeIt()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var first = new RootObjectDefinition(typeof(Tracked));
        first.PropertyValues.Add("Second", new RuntimeObjectReference("second"));
        first.PropertyValues.Add("Other", new RuntimeObjectReference("dependant"));
        factory.RegisterObjectDefinition("first", first);
        var user = new RootObjectDefinition(typeof(User)) { DependsOn = new[] { "first" } };
        user.PropertyValues.Add("Used", new RuntimeObjectReference("first"));
        factory.RegisterObjectDefinition("dependant", user);
        Register(factory, "second", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node();
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        var made = (Tracked) creator.GetResult();
        var dependant = (User) made.Other;
        factory.Dispose();

        Assert.That(dependant.Disposals, Is.EqualTo(1));
        Assert.That(dependant.DisposalsWhenDisposed, Is.Zero);
        Assert.That(made.Disposals, Is.EqualTo(1));
    }

    /// <summary>
    /// Nothing is left to the thread before the dependant is made, so the dependant is taken out of the cache.
    /// </summary>
    [Test]
    public void CachedDependantOfAnObjectLeftToItsCreatorIsDestroyedBeforeIt()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var first = new RootObjectDefinition(typeof(Tracked));
        first.PropertyValues.Add("Second", new RuntimeObjectReference("gate"));
        first.PropertyValues.Add("Other", new RuntimeObjectReference("dependant"));
        factory.RegisterObjectDefinition("first", first);
        var user = new RootObjectDefinition(typeof(User)) { DependsOn = new[] { "first" } };
        user.PropertyValues.Add("Used", new RuntimeObjectReference("first"));
        factory.RegisterObjectDefinition("dependant", user);
        factory.RegisterSingleton("gateCreator", new Creator(() =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node();
        }));
        // a prototype, which is not left to the thread
        factory.RegisterObjectDefinition("gate", new RootObjectDefinition
        {
            FactoryObjectName = "gateCreator",
            FactoryMethodName = nameof(Creator.Create),
            IsSingleton = false
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        var made = (Tracked) creator.GetResult();
        var dependant = (User) made.Other;

        Assert.That(dependant.Disposals, Is.EqualTo(1));
        Assert.That(dependant.DisposalsWhenDisposed, Is.Zero);
        Assert.That(made.Disposals, Is.EqualTo(1));
        Assert.That(factory.GetSingletonNames(), Has.No.Member("dependant"));
    }

    [Test]
    public void NestedSingletonIsDestroyedAfterTheOneThatNeedsIt()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        factory.RegisterObjectDefinition("user", definition);
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        var user = (User) creator.GetResult();

        Assert.That(user.DisposalsWhenInitialized, Is.Zero);
        Assert.That(user.DisposalsWhenDisposed, Is.Zero);
        Assert.That(user.Used.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void SingletonMadeByACreationThatFailsAfterADisposalIsDestroyed()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        definition.PropertyValues.Add("Then", new RuntimeObjectReference("failing"));
        factory.RegisterObjectDefinition("user", definition);
        var used = new Tracked { Other = new Node() };
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return used;
        });
        Register(factory, "failing", () => throw new InvalidOperationException("no"));

        TestThread creator = TestThread.Start(() => factory.GetObject("user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        // the disposal has removed it
        factory.RegisterSingleton("failingCreator", new Creator(() => throw new InvalidOperationException("no")));
        goOn.Set();

        Assert.That(creator.GetException(), Is.InstanceOf<ObjectCreationException>());
        Assert.That(used.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void DestructionThatThrowsKeepsNeitherTheRestNorWhatTheCreationThrew([Values] bool creationFails)
    {
        var factory = new ThrowingObjectFactory(creationFails ? "used" : "user");
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        if (creationFails)
        {
            definition.PropertyValues.Add("Then", new RuntimeObjectReference("failing"));
        }

        factory.RegisterObjectDefinition("user", definition);
        var used = new Tracked { Other = new Node() };
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return used;
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        if (creationFails)
        {
            Register(factory, "failing", () => throw new InvalidOperationException("no"));
        }

        goOn.Set();

        if (creationFails)
        {
            Assert.That(creator.GetException(), Is.InstanceOf<ObjectCreationException>());
        }
        else
        {
            Assert.That(creator.GetResult(), Is.InstanceOf<User>());
            Assert.That(used.Disposals, Is.EqualTo(1));
        }
    }

    [Test]
    public void FactoryObjectLeftToItsCreatorIsAskedForItsProductBeforeItIsDestroyed()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var making = new MakingFactory();
        Register(factory, "made", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return making;
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("made"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();

        Assert.That(creator.GetResult(), Is.InstanceOf<Node>());
        Assert.That(making.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void CreationThatStartsWhileADisposalIsAtItsNameIsNotLost()
    {
        var factory = new HookedObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        using var creatingNext = new ManualResetEventSlim();
        using var goOnNext = new ManualResetEventSlim();
        using var nextMade = new ManualResetEventSlim();
        Register(factory, "first", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });
        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);

        TestThread next = null;
        factory.Destroying = name =>
        {
            if (name != "first" || next != null)
            {
                return;
            }

            goOn.Set();
            creator.GetResult();
            factory.RegisterSingleton("firstCreator", new Creator(() =>
            {
                creatingNext.Set();
                goOnNext.Wait(TestThread.Limit);
                return new Tracked { Other = new Node() };
            }));
            next = TestThread.Start(() =>
            {
                object made = factory.GetObject("first");
                nextMade.Set();
                return made;
            });
            // it creates one of its own, or gets the one that is there
            WaitHandle.WaitAny(new[] { creatingNext.WaitHandle, nextMade.WaitHandle }, TestThread.Limit);
        };
        DisposeOnItsOwnThread(factory).GetResult();
        goOnNext.Set();
        var late = (Tracked) next.GetResult();

        // either is right: destroyed, or kept for the next disposal
        Assert.That(late.Disposals == 1 || ReferenceEquals(factory.GetSingleton("first"), late), Is.True);
    }

    /// <summary>
    /// A creation can start when the old definition is forgotten and its singleton is not destroyed yet.
    /// </summary>
    [Test]
    public void SingletonMadeFromTheNewDefinitionKeepsItsPlace([Values] bool finished)
    {
        var factory = new HookedObjectFactory();
        factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Node)));
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        using var done = new ManualResetEventSlim();
        TestThread creator = null;
        factory.Destroying = name =>
        {
            if (name != "first" || creator != null)
            {
                return;
            }

            creator = TestThread.Start(() =>
            {
                object made = factory.GetObject("first");
                done.Set();
                return made;
            });
            (finished ? done : creating).Wait(TestThread.Limit);
        };

        Register(factory, "first", () =>
        {
            creating.Set();
            if (!finished)
            {
                goOn.Wait(TestThread.Limit);
            }

            return new Tracked { Other = new Node() };
        });
        goOn.Set();
        var first = (Tracked) creator.GetResult();

        Assert.That(first.Disposals, Is.Zero);
        Assert.That(factory.GetObject("first"), Is.SameAs(first));
    }

    [Test]
    public void WrappedSingletonWhoseDefinitionIsReplacedWhileItIsCreatedIsNotKept()
    {
        var factory = new WrappingObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        Register(factory, "first", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Node();
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Node)));
        goOn.Set();
        creator.GetResult();

        Assert.That(factory.SingletonNames, Has.No.Member("first"));
        Assert.That(factory.GetSingletonNames(), Has.No.Member("first"));
    }

    [Test]
    public void CreationGetsTheSameSingletonAgainAfterADisposal()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        definition.PropertyValues.Add("Then", new RuntimeObjectReference("used"));
        factory.RegisterObjectDefinition("user", definition);
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        // the disposal has removed it
        factory.RegisterSingleton("usedCreator", new Creator(() => new Tracked { Other = new Node() }));
        goOn.Set();
        var user = (User) creator.GetResult();

        Assert.That(user.Then, Is.SameAs(user.Used));
        Assert.That(user.DisposalsWhenDisposed, Is.Zero);
        Assert.That(user.Used.Disposals, Is.EqualTo(1));
        Assert.That(factory.GetSingletonNames(), Has.No.Member("used"));
    }

    [Test]
    public void FactoryObjectLeftToItsCreatorGivesTheCreationOneProduct()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        RootObjectDefinition definition = Referring("made");
        definition.PropertyValues.Add("Second", new RuntimeObjectReference("made"));
        factory.RegisterObjectDefinition("first", definition);
        var making = new MakingFactory();
        Register(factory, "made", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return making;
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        // the disposal has removed it
        factory.RegisterSingleton("madeCreator", new Creator(() => new MakingFactory()));
        goOn.Set();
        var first = (Tracked) creator.GetResult();

        Assert.That(first.Second, Is.SameAs(first.Other));
        Assert.That(making.Disposals, Is.EqualTo(1));
    }

    /// <summary>
    /// It can use the one that the thread has to destroy.
    /// </summary>
    [Test]
    public void SingletonMadeAfterOneThatIsLeftToTheThreadIsDestroyedWithIt()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        definition.PropertyValues.Add("Then", new RuntimeObjectReference("later"));
        factory.RegisterObjectDefinition("user", definition);
        factory.RegisterObjectDefinition("later", Referring("used"));
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        var user = (User) creator.GetResult();

        Assert.That(((Tracked) user.Then).Disposals, Is.EqualTo(1));
        Assert.That(factory.GetSingletonNames(), Has.No.Member("later"));
    }

    [Test]
    public void WhatACachedFactoryObjectAsksForIsDestroyedAfterItsProductIsMade()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        Tracked used = null;
        factory.RegisterSingleton("made", new AskingFactory(() =>
        {
            used = (Tracked) factory.GetObject("used");
            return used.Disposals;
        }));
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });

        TestThread creator = TestThread.Start(() => factory.GetObject("made"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();

        Assert.That(creator.GetResult(), Is.EqualTo(0));
        Assert.That(used.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void WhatAnObjectToConfigureAsksForIsDestroyedAfterItIsConfigured()
    {
        var factory = new DefaultListableObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var definition = new RootObjectDefinition(typeof(User));
        definition.PropertyValues.Add("Used", new RuntimeObjectReference("used"));
        factory.RegisterObjectDefinition("user", definition);
        Register(factory, "used", () =>
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
            return new Tracked { Other = new Node() };
        });
        var user = new User();

        TestThread creator = TestThread.Start(() => factory.ConfigureObject(user, "user"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        DisposeOnItsOwnThread(factory).GetResult();
        goOn.Set();
        creator.GetResult();

        Assert.That(user.DisposalsWhenInitialized, Is.Zero);
        Assert.That(user.Used.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void ReplacedSingletonCanGetTheNewOneAndDisposeTheFactory()
    {
        var factory = new DefaultListableObjectFactory();
        Tracked made = null;
        factory.RegisterSingleton("first", new Disposable(() =>
        {
            made = (Tracked) factory.GetObject("first");
            factory.Dispose();
        }));

        factory.RegisterObjectDefinition("first", new RootObjectDefinition(typeof(Tracked)));

        Assert.That(made, Is.Not.Null);
        Assert.That(made.Disposals, Is.EqualTo(1));
    }

    [Test]
    public void LoggerThatThrowsDoesNotKeepWhatIsLeftToTheThreadLater()
    {
        var logger = new LoggerThatThrows();
        var factory = new LoggingObjectFactory(logger);
        factory.RegisterObjectDefinition("node", new RootObjectDefinition(typeof(Node)));
        factory.RegisterObjectDefinition("first", Referring("second"));
        Register(factory, "second", () =>
        {
            factory.Dispose();
            return new Node();
        });

        var first = (Tracked) TestThread.Start(() =>
        {
            logger.Throws = true;
            try
            {
                factory.GetObject("node");
            }
            catch (InvalidOperationException)
            {
                // what the logger threw
            }

            logger.Throws = false;
            return factory.GetObject("first");
        }).GetResult();

        Assert.That(first.Disposals, Is.EqualTo(1));
    }

    private static TestThread DisposeOnItsOwnThread(DefaultListableObjectFactory factory) => TestThread.Start(() =>
    {
        factory.Dispose();
        return null;
    });

    /// <summary>
    /// Runs <paramref name="meanwhile"/> while a thread creates the object "first", which the factory must not keep,
    /// and has to destroy once, and only when it is made.
    /// </summary>
    private static void AssertSingletonCreatedByAnotherThread(bool cachedEarly, Action<DestroyingObjectFactory> meanwhile,
        int disposalsWhenMade)
    {
        var factory = new DestroyingObjectFactory();
        using var creating = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        void Wait()
        {
            creating.Set();
            goOn.Wait(TestThread.Limit);
        }

        if (cachedEarly)
        {
            factory.RegisterObjectDefinition("first", Referring("second"));
            Register(factory, "second", () =>
            {
                Wait();
                // the circle still finds it
                return new Node { Other = factory.GetObject("first") };
            });
        }
        else
        {
            Register(factory, "first", () =>
            {
                Wait();
                return new Tracked { Other = new Node() };
            });
        }

        TestThread creator = TestThread.Start(() => factory.GetObject("first"));
        Assert.That(creating.Wait(TestThread.Limit), Is.True);
        TestThread.Start(() =>
        {
            meanwhile(factory);
            return null;
        }).GetResult();
        goOn.Set();
        var first = (Tracked) creator.GetResult();

        Assert.That(first.Disposals, Is.EqualTo(disposalsWhenMade));
        Assert.That(first.DisposedUnfinished, Is.False);
        Assert.That(factory.SingletonNames, Has.No.Member("first"));
        Assert.That(factory.GetSingletonNames(), Has.No.Member("first"));
        if (disposalsWhenMade == 0)
        {
            // one that is still usable, and not handed out again
            Assert.That(factory.GetObject("first"), Is.Not.SameAs(first));
        }

        factory.Dispose();

        Assert.That(first.Disposals, Is.EqualTo(1));
    }

    private static RootObjectDefinition Referring(string name)
    {
        var definition = new RootObjectDefinition(typeof(Tracked));
        definition.PropertyValues.Add("Other", new RuntimeObjectReference(name));
        return definition;
    }

    private static void Register(DefaultListableObjectFactory factory, string name, Func<object> create)
    {
        string creator = name + "Creator";
        factory.RegisterSingleton(creator, new Creator(create));
        factory.RegisterObjectDefinition(name, new RootObjectDefinition
        {
            FactoryObjectName = creator,
            FactoryMethodName = nameof(Creator.Create)
        });
    }

    public class Node
    {
        public object Other { get; set; }
    }

    /// <summary>
    /// Counts its disposals, and knows whether it had got its property by then.
    /// </summary>
    public class Tracked : IDisposable
    {
        private object _other;
        private int _disposals;

        public object Other
        {
            get => _other;
            set
            {
                // widens the time in which the object is in the cache and not finished
                Thread.Yield();
                _other = value;
            }
        }

        public object Second { get; set; }

        public int Disposals => _disposals;

        public bool DisposedUnfinished { get; private set; }

        public void Dispose()
        {
            DisposedUnfinished |= _other == null;
            Interlocked.Increment(ref _disposals);
        }
    }

    /// <summary>
    /// Says whether what it uses was disposed when it was initialized, and when it was disposed.
    /// </summary>
    public class User : IInitializingObject, IDisposable
    {
        public Tracked Used { get; set; }

        public object Then { get; set; }

        public int Disposals { get; private set; }

        public int DisposalsWhenInitialized { get; private set; } = -1;

        public int DisposalsWhenDisposed { get; private set; } = -1;

        public void AfterPropertiesSet() => DisposalsWhenInitialized = Used.Disposals;

        public void Dispose()
        {
            Disposals++;
            DisposalsWhenDisposed = Used.Disposals;
        }
    }

    public sealed class MakingFactory : IFactoryObject, IDisposable
    {
        public int Disposals { get; private set; }

        public object GetObject() => Disposals == 0 ? new Node() : throw new ObjectDisposedException(nameof(MakingFactory));

        public Type ObjectType => typeof(Node);

        public bool IsSingleton => true;

        public void Dispose() => Disposals++;
    }

    public sealed class AskingFactory(Func<object> make) : IFactoryObject
    {
        public object GetObject() => make();

        public Type ObjectType => typeof(object);

        public bool IsSingleton => true;
    }

    public class Creator(Func<object> create)
    {
        public object Create() => create();
    }

    public class Disposable(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }

    public class Replacement(object original)
    {
        public object Original => original;
    }

    private sealed class DestroyingObjectFactory : DefaultListableObjectFactory
    {
        public void Destroy(string name) => DestroySingleton(name);
    }

    private sealed class ReplacingObjectFactory : DefaultListableObjectFactory
    {
        public void Add(string name, object singleton) => AddSingleton(name, singleton);

        public void Remove(string name) => RemoveSingleton(name);

        protected override void AddSingleton(string name, object singleton) =>
            base.AddSingleton(name, new Replacement(singleton));
    }

    private sealed class LoggingObjectFactory : DefaultListableObjectFactory
    {
        public LoggingObjectFactory(ILogger logger) => log = logger;
    }

    private sealed class LoggerThatThrows : ILogger
    {
        public bool Throws { get; set; }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (Throws && formatter(state, exception).Contains("returning instance for"))
            {
                throw new InvalidOperationException("planned");
            }
        }
    }

    private sealed class ThrowingObjectFactory(string broken) : DefaultListableObjectFactory
    {
        protected override void DestroyObject(string name, object target)
        {
            if (name == broken)
            {
                throw new NotSupportedException("broken");
            }

            base.DestroyObject(name, target);
        }
    }

    private sealed class HookedObjectFactory : DefaultListableObjectFactory
    {
        public Action<string> Destroying { get; set; }

        protected override void DestroySingleton(string name)
        {
            Destroying?.Invoke(name);
            base.DestroySingleton(name);
        }
    }

    // wraps one singleton where it keeps it
    private sealed class WrappingObjectFactory : DefaultListableObjectFactory
    {
        protected override void AddSingleton(string name, object singleton) =>
            base.AddSingleton(name, name == "first" ? new Replacement(singleton) : singleton);
    }

    private sealed class ScopedObjectFactory : DefaultListableObjectFactory
    {
        public object Scoped { get; set; }

        public override object GetSingleton(string objectName) => Scoped ?? base.GetSingleton(objectName);
    }
}
