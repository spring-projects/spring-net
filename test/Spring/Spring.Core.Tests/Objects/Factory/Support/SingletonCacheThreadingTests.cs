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
using NUnit.Framework;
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

    private sealed class ReplacingObjectFactory : DefaultListableObjectFactory
    {
        public void Add(string name, object singleton) => AddSingleton(name, singleton);

        public void Remove(string name) => RemoveSingleton(name);

        protected override void AddSingleton(string name, object singleton) =>
            base.AddSingleton(name, new Replacement(singleton));
    }

    private sealed class ScopedObjectFactory : DefaultListableObjectFactory
    {
        public object Scoped { get; set; }

        public override object GetSingleton(string objectName) => Scoped ?? base.GetSingleton(objectName);
    }
}
