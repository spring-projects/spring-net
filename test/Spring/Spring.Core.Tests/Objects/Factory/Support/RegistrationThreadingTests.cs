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
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spring.Objects.Factory.Config;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Definitions, aliases, singletons and dependencies that are registered while other threads use the factory.
/// </summary>
/// <remarks>
/// What goes wrong without care depends on how the threads meet, so each test goes on for a time instead of a number
/// of rounds.
/// </remarks>
[TestFixture]
public class RegistrationThreadingTests
{
    private const int WriterCount = 4;

    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(3);

    [Test]
    public void DefinitionsAreFoundWhileOthersAreRegistered()
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            string[] known = Names("known", 100);
            foreach (string name in known)
            {
                factory.RegisterObjectDefinition(name, Definition());
            }

            factory.GetObject(known[0]);

            ReadWhileWriting(
                () =>
                {
                    foreach (string name in Names("added", 1000))
                    {
                        factory.RegisterObjectDefinition(name, Definition());
                    }
                },
                () =>
                {
                    foreach (string name in known)
                    {
                        if (!factory.ContainsObjectDefinition(name) || factory.GetObjectDefinition(name) == null)
                        {
                            throw new InvalidOperationException(name + " was not found");
                        }

                        factory.GetObject(name);
                    }
                });
        });
    }

    [Test]
    public void DefinitionsRegisteredBySeveralThreadsAreAllKept()
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            string[] shared = Names("shared", 50);

            InParallel(writer =>
            {
                // the names that all writers register are replaced by the later ones, and listed once
                foreach (string name in Names("own" + writer + "-", 200).Concat(shared))
                {
                    factory.RegisterObjectDefinition(name, Definition());
                }
            });

            string[] expected = Enumerable.Range(0, WriterCount)
                .SelectMany(writer => Names("own" + writer + "-", 200))
                .Concat(shared)
                .ToArray();
            IReadOnlyList<string> names = factory.GetObjectDefinitionNames();
            Assert.That(names, Is.EquivalentTo(expected));
            Assert.That(factory.ObjectDefinitionCount, Is.EqualTo(expected.Length));
            // in the order in which each writer registered them
            Assert.That(names.Where(name => name.StartsWith("own0-")), Is.EqualTo(Names("own0-", 200)));
        });
    }

    [Test]
    public void NamesCanBeWalkedWhileDefinitionsAreRegistered([Values] bool afterTheFirstObject)
    {
        using var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("first", Definition());
        if (afterTheFirstObject)
        {
            factory.GetObject("first");
        }

        var walked = new List<string>();
        foreach (string name in factory.GetObjectDefinitionNames())
        {
            factory.RegisterObjectDefinition(name + "Copy", Definition());
            walked.Add(name);
        }

        Assert.That(walked, Is.EqualTo(new[] { "first" }));
        Assert.That(factory.GetObjectDefinitionNames(), Is.EqualTo(new[] { "first", "firstCopy" }));
    }

    [Test]
    public void AliasesRegisteredBySeveralThreadsAreAllKept()
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            factory.RegisterObjectDefinition("target", Definition());

            InParallel(writer =>
            {
                foreach (string alias in Names("alias" + writer + "-", 200))
                {
                    factory.RegisterAlias("target", alias);
                }
            });

            string[] expected = Enumerable.Range(0, WriterCount)
                .SelectMany(writer => Names("alias" + writer + "-", 200))
                .ToArray();
            IReadOnlyList<string> aliases = factory.GetAliases("target");
            Assert.That(aliases, Is.EquivalentTo(expected));
            Assert.That(aliases.Where(alias => alias.StartsWith("alias0-")), Is.EqualTo(Names("alias0-", 200)));
            object target = factory.GetObject("target");
            Assert.That(expected.Select(factory.GetObject), Is.All.SameAs(target));
        });
    }

    [Test]
    public void AliasesCanBeReadWhileOthersAreRegistered()
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            factory.RegisterObjectDefinition("target", Definition());
            factory.RegisterAlias("target", "known");
            object target = factory.GetObject("target");

            ReadWhileWriting(
                () =>
                {
                    foreach (string alias in Names("added", 1000))
                    {
                        factory.RegisterAlias("other", alias);
                    }
                },
                () =>
                {
                    if (factory.GetObject("known") != target || factory.GetAliases("target").Single() != "known")
                    {
                        throw new InvalidOperationException("the alias was not found");
                    }
                });
        });
    }

    [Test]
    public void DependenciesAreResolvedWhileOthersAreRegistered()
    {
        // any type can stand for a dependency whose value is an object factory
        Type[] others = typeof(string).Assembly.GetExportedTypes().Where(type => type != typeof(object)).Take(500).ToArray();

        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            var service = new Service();
            factory.RegisterResolvableDependency(typeof(Service), service);
            factory.RegisterObjectDefinition("user", new RootObjectDefinition(typeof(ServiceUser), false)
            {
                AutowireMode = AutoWiringMode.Constructor
            });

            ReadWhileWriting(
                () =>
                {
                    foreach (Type type in others)
                    {
                        factory.RegisterResolvableDependency(type, factory);
                    }
                },
                () =>
                {
                    if (((ServiceUser) factory.GetObject("user")).Service != service)
                    {
                        throw new InvalidOperationException("the dependency was not found");
                    }
                });
        });
    }

    /// <summary>
    /// A factory that is only given singletons never creates an object. Its frozen configuration lets it remember
    /// which names have a type.
    /// </summary>
    [Test]
    public void SingletonsRegisteredBySeveralThreadsAreAllFoundByType([Values] bool frozen)
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            if (frozen)
            {
                factory.FreezeConfiguration();
            }

            ReadWhileWriting(
                () => InParallel(writer =>
                {
                    foreach (string name in Names("singleton" + writer + "-", 50))
                    {
                        factory.RegisterSingleton(name, new Service());
                    }
                }),
                () => factory.GetObjectNamesForType(typeof(Service)));

            Assert.That(factory.GetObjectNamesForType(typeof(Service)), Has.Count.EqualTo(WriterCount * 50));
        });
    }

    /// <summary>
    /// The registration comes while the definitions are looked through, as it can from another thread.
    /// </summary>
    [Test]
    public void ASingletonThatADefinitionReplacesDuringALookupByTypeIsFound()
    {
        using var factory = new RegisteringObjectFactory();
        factory.RegisterSingleton("service", new Service());
        factory.RegisterObjectDefinition("other", Definition());
        factory.BeforeTypeOfOther = () => factory.RegisterObjectDefinition("service", new RootObjectDefinition(typeof(Service)));

        Assert.That(factory.GetObjectNamesForType(typeof(Service)), Is.EqualTo(new[] { "service" }));
    }

    [Test]
    public void SingletonsCanBeCreatedWhileDefinitionsAreRegistered()
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            ReadWhileWriting(
                () =>
                {
                    foreach (string name in Names("added", 500))
                    {
                        factory.RegisterObjectDefinition(name, new RootObjectDefinition(typeof(object)) { IsLazyInit = true });
                    }
                },
                factory.PreInstantiateSingletons);
        });
    }

    /// <summary>
    /// The merged definition is remembered. It must not be one of a definition that another thread has replaced.
    /// </summary>
    [Test]
    public void ADefinitionReplacedWhileItIsMergedIsNotRemembered()
    {
        using var factory = new RegisteringObjectFactory();
        factory.RegisterObjectDefinition("replaced", Definition(typeof(object), false));
        factory.GetObject("replaced");
        factory.RegisterObjectDefinition("replaced", Definition(typeof(Service), false));
        factory.BeforeMerge = () => factory.RegisterObjectDefinition("replaced", Definition(typeof(OtherService), false));

        factory.GetObject("replaced");

        Assert.That(factory.GetObject("replaced"), Is.InstanceOf<OtherService>());
    }

    [Test]
    public void ASingletonIsCreatedFromTheDefinitionThatReplacedTheOneReadBefore([Values] bool byASingleton)
    {
        using var factory = new RegisteringObjectFactory();
        factory.RegisterObjectDefinition("replaced", Definition(typeof(Service), true));
        factory.BeforeCreate = () => factory.RegisterObjectDefinition("replaced", Definition(typeof(OtherService), byASingleton));

        object first = factory.GetObject("replaced");

        // a prototype takes over with the next call, because this one had already asked for a singleton
        Assert.That(first, byASingleton ? Is.InstanceOf<OtherService>() : Is.InstanceOf<Service>());
        object next = factory.GetObject("replaced");
        Assert.That(next, Is.InstanceOf<OtherService>());
        Assert.That(factory.GetObject("replaced"), byASingleton ? Is.SameAs(next) : Is.Not.SameAs(next));
    }

    [Test]
    public void ASingletonWhoseDefinitionIsReplacedWhileItIsCreatedIsNotKept()
    {
        var factory = new DefaultListableObjectFactory();
        int disposed = 0;
        factory.RegisterSingleton("creator", new SingletonCacheThreadingTests.Creator(() =>
        {
            factory.RegisterObjectDefinition("replaced", Definition(typeof(Service), true));
            return new SingletonCacheThreadingTests.Disposable(() => disposed++);
        }));
        factory.RegisterObjectDefinition("replaced", new RootObjectDefinition
        {
            FactoryObjectName = "creator",
            FactoryMethodName = nameof(SingletonCacheThreadingTests.Creator.Create)
        });

        Assert.That(factory.GetObject("replaced"), Is.InstanceOf<SingletonCacheThreadingTests.Disposable>());
        Assert.That(factory.GetObject("replaced"), Is.InstanceOf<Service>());
        // the replacement did not find it in the cache, so it is only the factory that destroys it
        Assert.That(disposed, Is.Zero);

        factory.Dispose();

        Assert.That(disposed, Is.EqualTo(1));
    }

    [Test]
    public void ASingletonThatIsNotKeptIsDestroyedWithItsOwnDefinition()
    {
        var factory = new DefaultListableObjectFactory();
        var closing = new Closing();
        factory.RegisterSingleton("creator", new SingletonCacheThreadingTests.Creator(() =>
        {
            factory.RegisterObjectDefinition("replaced", Definition(typeof(Service), true));
            return closing;
        }));
        factory.RegisterObjectDefinition("replaced", new RootObjectDefinition
        {
            FactoryObjectName = "creator",
            FactoryMethodName = nameof(SingletonCacheThreadingTests.Creator.Create),
            DestroyMethodName = nameof(Closing.Close)
        });
        factory.GetObject("replaced");

        factory.Dispose();

        Assert.That(closing.Closed, Is.EqualTo(1));
    }

    /// <summary>
    /// The parent is replaced while it is merged for its child. Neither of them may be remembered.
    /// </summary>
    [Test]
    public void AChildMergedWhileItsParentIsReplacedIsNotRemembered([Values] bool singleton)
    {
        using var factory = new RegisteringObjectFactory();
        factory.RegisterObjectDefinition("parent", Definition(typeof(Service), true));
        factory.RegisterObjectDefinition("child", new ChildObjectDefinition("parent") { IsSingleton = singleton });
        factory.BeforeRootDefinition = () => factory.RegisterObjectDefinition("parent", Definition(typeof(OtherService), true));

        factory.GetObject("child");

        Assert.That(factory.GetObject("child"), Is.InstanceOf<OtherService>());
    }

    /// <summary>
    /// Who asks after a registration has returned gets an object of that definition or of a later one, also of a child
    /// of the registered definition.
    /// </summary>
    [Test]
    public void NobodyGetsTheObjectOfADefinitionReplacedBeforeTheyAskedForIt([Values] bool singleton, [Values] bool child)
    {
        Repeat(() =>
        {
            using var factory = new DefaultListableObjectFactory();
            string registeredName = child ? "parent" : "replaced";
            RootObjectDefinition Version(int version)
            {
                RootObjectDefinition definition = Definition(typeof(Versioned), singleton);
                definition.ConstructorArgumentValues.AddGenericArgumentValue(version);
                return definition;
            }

            factory.RegisterObjectDefinition(registeredName, Version(0));
            if (child)
            {
                factory.RegisterObjectDefinition("replaced", new ChildObjectDefinition("parent") { IsSingleton = singleton });
            }

            int Get() => ((Versioned) factory.GetObject("replaced")).Number;
            Get();
            int registered = 0;

            ReadWhileWriting(
                () =>
                {
                    for (int version = 1; version <= 100; version++)
                    {
                        factory.RegisterObjectDefinition(registeredName, Version(version));
                        Volatile.Write(ref registered, version);
                    }
                },
                () =>
                {
                    int before = Volatile.Read(ref registered);
                    int got = Get();
                    if (got < before)
                    {
                        throw new InvalidOperationException($"got version {got} after version {before} was registered");
                    }
                },
                readers: 4);

            Assert.That(Get(), Is.EqualTo(100));
        });
    }

    /// <summary>
    /// A logger can have a lock of its own, and be an object that the factory makes.
    /// </summary>
    [Test]
    public void ACreatedSingletonIsLoggedOutsideTheLockOfTheCache()
    {
        using var factory = new RegisteringObjectFactory();
        int logged = 0;
        factory.LogTo(new OnMessage("Cached shared instance", () =>
        {
            // stands for what such a logger does: another thread needs the lock while this one logs
            TestThread.Start(() => factory.SingletonCount).GetResult();
            logged++;
        }));
        factory.RegisterObjectDefinition("singleton", Definition());

        factory.GetObject("singleton");

        Assert.That(logged, Is.EqualTo(1));
    }

    private static void Repeat(Action round)
    {
        var time = Stopwatch.StartNew();
        do
        {
            round();
        } while (time.Elapsed < Budget);
    }

    private static void InParallel(Action<int> write)
    {
        using var start = new Barrier(WriterCount);
        TestThread[] threads = Enumerable.Range(0, WriterCount).Select(writer => TestThread.Start(() =>
        {
            start.SignalAndWait();
            write(writer);
            return null;
        })).ToArray();
        foreach (TestThread thread in threads)
        {
            thread.GetResult();
        }
    }

    /// <summary>
    /// Runs <paramref name="read"/> over and over in some threads while another one writes.
    /// </summary>
    private static void ReadWhileWriting(Action write, Action read, int readers = 2)
    {
        int writing = 1;
        using var start = new Barrier(readers + 1);
        TestThread[] reading = Enumerable.Range(0, readers).Select(_ => TestThread.Start(() =>
        {
            start.SignalAndWait();
            do
            {
                read();
            } while (Volatile.Read(ref writing) == 1);

            return null;
        })).ToArray();
        TestThread writer = TestThread.Start(() =>
        {
            start.SignalAndWait();
            try
            {
                write();
            }
            finally
            {
                Volatile.Write(ref writing, 0);
            }

            return null;
        });

        writer.GetResult();
        foreach (TestThread reader in reading)
        {
            reader.GetResult();
        }
    }

    private static string[] Names(string prefix, int count) => Enumerable.Range(0, count).Select(i => prefix + i).ToArray();

    private static RootObjectDefinition Definition() => new RootObjectDefinition(typeof(object));

    private static RootObjectDefinition Definition(Type type, bool singleton) => new RootObjectDefinition(type, singleton);

    public class Service
    {
    }

    public class OtherService
    {
    }

    public class ServiceUser(Service service)
    {
        public Service Service => service;
    }

    public class Versioned(int number)
    {
        public int Number => number;
    }

    public class Closing
    {
        public int Closed { get; private set; }

        public void Close() => Closed++;
    }

    private sealed class OnMessage(string start, Action action) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullLogger.Instance.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (formatter(state, exception).StartsWith(start, StringComparison.Ordinal))
            {
                action();
            }
        }
    }

    private sealed class RegisteringObjectFactory : DefaultListableObjectFactory
    {
        public Action BeforeTypeOfOther { get; set; }

        public Action BeforeMerge { get; set; }

        public Action BeforeCreate { get; set; }

        public Action BeforeRootDefinition { get; set; }

        public void LogTo(ILogger logger) => log = logger;

        protected override RootObjectDefinition CreateRootObjectDefinition(IObjectDefinition templateDefinition)
        {
            if (BeforeRootDefinition is { } register)
            {
                BeforeRootDefinition = null;
                register();
            }

            return base.CreateRootObjectDefinition(templateDefinition);
        }

        protected override RootObjectDefinition GetMergedObjectDefinition(string name, IObjectDefinition od)
        {
            if (BeforeMerge is { } register)
            {
                BeforeMerge = null;
                register();
            }

            return base.GetMergedObjectDefinition(name, od);
        }

        protected override object CreateAndCacheSingletonInstance(string objectName, RootObjectDefinition objectDefinition, object[] arguments)
        {
            if (BeforeCreate is { } register)
            {
                BeforeCreate = null;
                register();
            }

            return base.CreateAndCacheSingletonInstance(objectName, objectDefinition, arguments);
        }

        protected override Type PredictObjectType(string objectName, RootObjectDefinition mod)
        {
            if (objectName == "other" && BeforeTypeOfOther is { } register)
            {
                BeforeTypeOfOther = null;
                register();
            }

            return base.PredictObjectType(objectName, mod);
        }
    }
}
