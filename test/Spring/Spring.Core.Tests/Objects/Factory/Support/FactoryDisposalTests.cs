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

namespace Spring.Objects.Factory.Support;

/// <summary>
/// What is left of the singletons of a factory after they are destroyed.
/// </summary>
[TestFixture]
public class FactoryDisposalTests
{
    [Test]
    public void SecondDisposalWaitsForTheInnerObjects()
    {
        var factory = new DefaultListableObjectFactory();
        using var destroying = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        int disposed = 0;
        CreateWithInnerObject(factory, () =>
        {
            if (Interlocked.Increment(ref disposed) == 1)
            {
                destroying.Set();
                goOn.Wait(TestThread.Limit);
            }
        });

        TestThread first = TestThread.Start(() =>
        {
            factory.Dispose();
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
        Assert.That(disposed, Is.EqualTo(1));
    }

    [Test]
    public void InnerObjectThatDisposesTheFactoryIsDisposedOnce()
    {
        var factory = new DefaultListableObjectFactory();
        int disposed = 0;
        CreateWithInnerObject(factory, () =>
        {
            if (++disposed == 1)
            {
                factory.Dispose();
            }
        });

        factory.Dispose();

        Assert.That(disposed, Is.EqualTo(1));
    }

    [Test]
    public void ReplacedFactoryObjectGivesItsOwnProduct()
    {
        using var factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("x", new RootObjectDefinition(typeof(FirstFactory)));
        Assert.That(factory.GetObject("x"), Is.EqualTo("first"));

        factory.RegisterObjectDefinition("x", new RootObjectDefinition(typeof(SecondFactory)));

        Assert.That(factory.GetObject("x"), Is.EqualTo("second"));
    }

    [Test]
    public void ProductIsForgottenForEveryCaseOfTheName()
    {
        using var factory = new DefaultListableObjectFactory(caseSensitive: false);
        factory.RegisterSingleton("x", new FirstFactory());
        Assert.That(factory.GetObject("X"), Is.EqualTo("first"));

        factory.RegisterObjectDefinition("x", new RootObjectDefinition(typeof(SecondFactory)));

        Assert.That(factory.GetObject("X"), Is.EqualTo("second"));
    }

    [Test]
    public void FactoryObjectThatIsReplacedWhileItMakesItsProductLeavesNone()
    {
        using var factory = new DefaultListableObjectFactory();
        using var making = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        factory.RegisterSingleton("x", new ProductFactory(() =>
        {
            making.Set();
            goOn.Wait(TestThread.Limit);
            return "first";
        }));

        TestThread maker = TestThread.Start(() => factory.GetObject("x"));
        Assert.That(making.Wait(TestThread.Limit), Is.True);
        factory.RegisterObjectDefinition("x", new RootObjectDefinition(typeof(SecondFactory)));
        goOn.Set();

        Assert.That(maker.GetResult(), Is.EqualTo("first"));
        Assert.That(factory.GetObject("x"), Is.EqualTo("second"));
    }

    /// <summary>
    /// Creates a singleton with an inner object that the factory has to dispose.
    /// </summary>
    private static void CreateWithInnerObject(DefaultListableObjectFactory factory, Action onDispose)
    {
        var inner = new RootObjectDefinition(typeof(Inner));
        inner.PropertyValues.Add("OnDispose", onDispose);
        var outer = new RootObjectDefinition(typeof(Outer));
        outer.PropertyValues.Add("Inner", inner);
        factory.RegisterObjectDefinition("outer", outer);
        factory.GetObject("outer");
    }

    public class Inner : IDisposable
    {
        public Action OnDispose { get; set; }

        public void Dispose() => OnDispose();
    }

    public class Outer
    {
        public Inner Inner { get; set; }
    }

    public class ProductFactory(Func<object> create) : IFactoryObject
    {
        public object GetObject() => create();

        public Type ObjectType => typeof(string);

        public bool IsSingleton => true;
    }

    public class FirstFactory() : ProductFactory(() => "first");

    public class SecondFactory() : ProductFactory(() => "second");
}
