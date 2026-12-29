/*
 * Copyright � 2002-2011 the original author or authors.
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

using System.Reflection;
using NUnit.Framework;
using Spring.Objects.Factory.Support;

namespace Spring.Objects.Factory;

/// <summary>
/// Unit tests for the method replacement functionality of the Spring IoC container.
/// </summary>
/// <remarks>
/// <p>
/// This encapsulates both generic method replacement and its specialization, the
/// method lookup variant.
/// </p>
/// </remarks>
/// <author>Rick Evans</author>
[TestFixture]
public sealed class MethodReplacerTests
{
    [Test]
    public void ReplacesAMethodWithAnInParameter()
    {
        RootObjectDefinition greeterDef = new(typeof(InParameterGreeter));
        ReplacedMethodOverride replaced = new("Greet", "replacer");
        replaced.AddTypeIdentifier("Int32");
        greeterDef.MethodOverrides.Add(replaced);

        DefaultListableObjectFactory factory = new();
        factory.RegisterObjectDefinition("greeter", greeterDef);
        factory.RegisterObjectDefinition("replacer", new RootObjectDefinition(typeof(FirstArgumentReplacer)));

        Assert.That(((InParameterGreeter) factory["greeter"]).Greet(3), Is.EqualTo("replaced 3"));
    }

    [Test]
    public void SunnyDayReplaceMethod()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ReturnsNullNewsFeedManager));
        managerDef.MethodOverrides.Add(new ReplacedMethodOverride("CreateNewsFeed", "replacer"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        INewsFeedManager manager = (INewsFeedManager) factory["manager"];
        NewsFeed feed1 = manager.CreateNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        Assert.That(feed1.Name, Is.EqualTo(NewsFeedFactory.DefaultName));
        NewsFeed feed2 = manager.CreateNewsFeed();
        // NewsFeedFactory always yields a new NewsFeed (see class definition below)...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void SunnyDayReplaceMethod_WithProtectedVirtual()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ProtectedReturnsNullNewsFeedManagerWithVirtualMethod));
        managerDef.MethodOverrides.Add(new ReplacedMethodOverride("CreateNewsFeed", "replacer"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        ProtectedReturnsNullNewsFeedManagerWithVirtualMethod manager = (ProtectedReturnsNullNewsFeedManagerWithVirtualMethod) factory["manager"];
        NewsFeed feed1 = manager.GrabNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The protected CreateNewsFeed() method is not being replaced.");
        Assert.That(feed1.Name, Is.EqualTo(NewsFeedFactory.DefaultName));
        NewsFeed feed2 = manager.GrabNewsFeed();
        // NewsFeedFactory always yields a new NewsFeed (see class definition below)...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void SunnyDayReplaceMethod_WithArgumentAcceptingReplacer()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(NewsFeedManagerWith_Replace_MethodThatTakesArguments));
        ReplacedMethodOverride theOverride = new ReplacedMethodOverride("CreateNewsFeed", "replacer");
        // we must specify parameter type fragments...
        theOverride.AddTypeIdentifier(typeof(string).FullName);
        managerDef.MethodOverrides.Add(theOverride);

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        NewsFeedManagerWith_Replace_MethodThatTakesArguments manager = (NewsFeedManagerWith_Replace_MethodThatTakesArguments) factory["manager"];
        NewsFeed feed1 = manager.CreateNewsFeed("So sad... to be all alone in the world");
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        Assert.That(feed1.Name, Is.EqualTo("So sad... to be all alone in the world"));
        NewsFeed feed2 = manager.CreateNewsFeed("Oh Muzzy!");
        // NewsFeedFactory always yields a new NewsFeed (see class definition below)...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void SunnyDayReplaceMethod_WithArgumentAcceptingReplacerWithNoOverloadingAndNoTypeFragmentsSpecified()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(NewsFeedManagerWith_Replace_MethodThatTakesArguments));
        ReplacedMethodOverride theOverride = new ReplacedMethodOverride("CreateNewsFeed", "replacer");
        // no need to specify parameter type fragments if we turn IsOverloaded off (the method is not overloaded)...
        theOverride.IsOverloaded = false;
        managerDef.MethodOverrides.Add(theOverride);

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        NewsFeedManagerWith_Replace_MethodThatTakesArguments manager = (NewsFeedManagerWith_Replace_MethodThatTakesArguments) factory["manager"];
        NewsFeed feed1 = manager.CreateNewsFeed("So sad... to be all alone in the world");
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        Assert.That(feed1.Name, Is.EqualTo("So sad... to be all alone in the world"));
        NewsFeed feed2 = manager.CreateNewsFeed("Oh Muzzy!");
        // NewsFeedFactory always yields a new NewsFeed (see class definition below)...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void SunnyDayReplaceMethod_WithReplacerThatReturnsVoid()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(DoNothingReplacer));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(NewsFeedManagerThatReturnsVoid));
        ReplacedMethodOverride theOverride = new ReplacedMethodOverride("DoSomething", "replacer");
        managerDef.MethodOverrides.Add(theOverride);

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        NewsFeedManagerThatReturnsVoid manager = (NewsFeedManagerThatReturnsVoid) factory["manager"];
        manager.DoSomething();
    }

    private static readonly object[] ReturnValues =
    {
        new object[] { nameof(ReturnsAllKinds.Int), 42 },
        new object[] { nameof(ReturnsAllKinds.Struct), new Price { Amount = 12.5m, Currency = "EUR" } },
        new object[] { nameof(ReturnsAllKinds.Enum), DayOfWeek.Friday },
        new object[] { nameof(ReturnsAllKinds.NullableInt), 42 },
        new object[] { nameof(ReturnsAllKinds.NullableInt), null },
        new object[] { nameof(ReturnsAllKinds.Class), "text" },
        new object[] { nameof(ReturnsAllKinds.Class), null }
    };

    [TestCaseSource(nameof(ReturnValues))]
    public void ReplacedMethodReturnsWhatTheReplacerReturns(string method, object value)
    {
        Assert.That(Call(ReplaceAll(value), method), Is.EqualTo(value));
    }

    [TestCase(nameof(ReturnsAllKinds.Int))]
    [TestCase(nameof(ReturnsAllKinds.Struct))]
    [TestCase(nameof(ReturnsAllKinds.Enum))]
    public void ReplacerThatReturnsNullForAValueType(string method)
    {
        Assert.That(() => Call(ReplaceAll(null), method), Throws.TargetInvocationException
            .With.InnerException.TypeOf<InvalidOperationException>()
            .And.InnerException.Message.Contains(typeof(ReturnsAllKinds).FullName + "." + method));
    }

    [Test]
    public void ReplacerThatReturnsAnotherType()
    {
        Assert.That(() => ReplaceAll(42L).Int(), Throws.TypeOf<InvalidCastException>());
        Assert.That(() => ReplaceAll(42).Class(), Throws.TypeOf<InvalidCastException>());
    }

    [Test]
    public void LookupMethodReturnsAStruct()
    {
        Price price = new Price { Amount = 12.5m, Currency = "EUR" };
        RootObjectDefinition definition = new RootObjectDefinition(typeof(ReturnsAllKinds));
        definition.MethodOverrides.Add(new LookupMethodOverride("Struct", "price"));
        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("target", definition);
        factory.RegisterSingleton("price", price);

        Assert.That(((ReturnsAllKinds) factory.GetObject("target")).Struct(), Is.EqualTo(price));
    }

    private static object Call(ReturnsAllKinds target, string method)
    {
        return typeof(ReturnsAllKinds).GetMethod(method).Invoke(target, null);
    }

    private static ReturnsAllKinds ReplaceAll(object value)
    {
        RootObjectDefinition definition = new RootObjectDefinition(typeof(ReturnsAllKinds));
        foreach (string method in new[] { "Int", "Struct", "Enum", "NullableInt", "Class" })
        {
            definition.MethodOverrides.Add(new ReplacedMethodOverride(method, "replacer"));
        }

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("target", definition);
        factory.RegisterSingleton("replacer", new ValueReplacer(value));
        return (ReturnsAllKinds) factory.GetObject("target");
    }

    public class ReturnsAllKinds
    {
        public virtual int Int() => 0;

        public virtual Price Struct() => default;

        public virtual DayOfWeek Enum() => default;

        public virtual int? NullableInt() => 0;

        public virtual string Class() => "";
    }

    public struct Price
    {
        public decimal Amount;
        public string Currency;
    }

    private sealed class ValueReplacer : IMethodReplacer
    {
        private readonly object _value;

        public ValueReplacer(object value)
        {
            _value = value;
        }

        public object Implement(object target, MethodInfo method, object[] arguments) => _value;
    }

    /// <summary>
    /// We don't specify any type fragments, so the method overload check will never pass.
    /// </summary>
    [Test]
    public void SunnyDayReplaceMethod_WithArgumentAcceptingReplacerWithNoTypeFragmentsSpecified()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(NewsFeedManagerWith_Replace_MethodThatTakesArguments));
        managerDef.MethodOverrides.Add(new ReplacedMethodOverride("CreateNewsFeed", "replacer"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        NewsFeedManagerWith_Replace_MethodThatTakesArguments manager = (NewsFeedManagerWith_Replace_MethodThatTakesArguments) factory["manager"];
        Assert.Throws<NotImplementedException>(() => manager.CreateNewsFeed("So sad... to be all alone in the world"));
    }

    /// <summary>
    /// A class that requires two lookup method injections.
    /// </summary>
    [Test]
    public void LookupMethodMultiple()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition testObjectDef = new RootObjectDefinition(typeof(TestObject));
        testObjectDef.IsSingleton = false;
        testObjectDef.PropertyValues.Add("name", "Miki Nakatani");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(TestObjectAndNewsFeedFactory));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateTestObject", "test"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        factory.RegisterObjectDefinition("test", testObjectDef);
        TestObjectAndNewsFeedFactory manager = (TestObjectAndNewsFeedFactory) factory["manager"];

        INewsFeedManager newsFeedManager = manager;
        NewsFeed feed1 = newsFeedManager.CreateNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        NewsFeed feed2 = newsFeedManager.CreateNewsFeed();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);

        ITestObjectFactory toFactory = manager;
        ITestObject to1 = toFactory.CreateTestObject();
        Assert.That(to1, Is.Not.Null, "The CreateTestObject() method is not being replaced.");
        ITestObject to2 = toFactory.CreateTestObject();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(to1, to2), Is.False);
    }

    /// <summary>
    /// A class that requires both lookup method and replace method injection.
    /// </summary>
    [Test]
    public void LookupAndReplaceMethod()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition testObjectDef = new RootObjectDefinition(typeof(TestObject));
        testObjectDef.IsSingleton = false;
        testObjectDef.PropertyValues.Add("name", "Miki Nakatani");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(TestObjectAndNewsFeedFactory));
        managerDef.MethodOverrides.Add(new ReplacedMethodOverride("CreateNewsFeed", "replacer"));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateTestObject", "test"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        factory.RegisterObjectDefinition("test", testObjectDef);
        TestObjectAndNewsFeedFactory manager = (TestObjectAndNewsFeedFactory) factory["manager"];

        INewsFeedManager newsFeedManager = manager;
        NewsFeed feed1 = newsFeedManager.CreateNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        NewsFeed feed2 = newsFeedManager.CreateNewsFeed();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);

        ITestObjectFactory toFactory = manager;
        ITestObject to1 = toFactory.CreateTestObject();
        Assert.That(to1, Is.Not.Null, "The CreateTestObject() method is not being replaced.");
        ITestObject to2 = toFactory.CreateTestObject();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(to1, to2), Is.False);
    }

    /// <summary>
    /// Lookup method injection on an (interface) method that returns null.
    /// </summary>
    [Test]
    public void LookupMethodWithNullMethod()
    {
        try
        {
            RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
            feedDef.IsSingleton = false;
            feedDef.PropertyValues.Add("name", "Bingo");

            RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ReturnsNullNewsFeedManager));
            managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

            DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
            factory.RegisterObjectDefinition("manager", managerDef);
            factory.RegisterObjectDefinition("feed", feedDef);
            INewsFeedManager manager = (INewsFeedManager) factory["manager"];
            NewsFeed feed1 = manager.CreateNewsFeed();
            Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
            NewsFeed feed2 = manager.CreateNewsFeed();
            // assert that the object (prototype) is definitely being looked up each time...
            Assert.That(ReferenceEquals(feed1, feed2), Is.False);
        }
        catch (Exception ex)
        {
            Console.Out.WriteLine("ex = {0}", ex);
        }
    }

    /// <summary>
    /// Lookup method injection on an (interface) method that returns null.
    /// </summary>
    /// <remarks>
    /// <p>
    /// The only difference from the previous (similarly named) test is that
    /// constructor arguments are passed to the (er) constructor as it (the
    /// dynamic subclass) is being instantiated by the container.
    /// </p>
    /// </remarks>
    [Test]
    public void LookupMethodWithNullMethodInstantiatedWithCtorArg()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ReturnsNullNewsFeedManager));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));
        managerDef.ConstructorArgumentValues.AddNamedArgumentValue("name", "Bingo");

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        ReturnsNullNewsFeedManager manager = (ReturnsNullNewsFeedManager) factory["manager"];
        Assert.That(manager.Name, Is.EqualTo("Bingo"));
        NewsFeed feed1 = manager.CreateNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        NewsFeed feed2 = manager.CreateNewsFeed();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void LookupMethodWithAbstractMethod()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(AbstractNewsFeedManager));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        INewsFeedManager manager = (INewsFeedManager) factory["manager"];
        NewsFeed feed1 = manager.CreateNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        NewsFeed feed2 = manager.CreateNewsFeed();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    /// <summary>
    /// Protected methods can also be method injected.
    /// </summary>
    [Test]
    public void LookupMethodWithVirtualProtectedMethod()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ProtectedReturnsNullNewsFeedManagerWithVirtualMethod));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        ProtectedReturnsNullNewsFeedManagerWithVirtualMethod manager = (ProtectedReturnsNullNewsFeedManagerWithVirtualMethod) factory["manager"];
        NewsFeed feed1 = manager.GrabNewsFeed();
        Assert.That(feed1, Is.Not.Null, "The CreateNewsFeed() method is not being replaced.");
        NewsFeed feed2 = manager.GrabNewsFeed();
        // assert that the object (prototype) is definitely being looked up each time...
        Assert.That(ReferenceEquals(feed1, feed2), Is.False);
    }

    [Test]
    public void FailWithLookupMethodOnSealedClass()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(SealedReturnsNullNewsFeedManager));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        Assert.Throws<ObjectCreationException>(() => factory.GetObject("manager"));
    }

    [Test]
    public void FailWithReplaceMethodOnSealedClass()
    {
        RootObjectDefinition replacerDef = new RootObjectDefinition(typeof(NewsFeedFactory));

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(SealedReturnsNullNewsFeedManager));
        managerDef.MethodOverrides.Add(new ReplacedMethodOverride("CreateNewsFeed", "replacer"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("replacer", replacerDef);
        Assert.Throws<ObjectCreationException>(() => factory.GetObject("manager"));
    }

    /// <summary>
    /// Tests that one cannot (obviously) override a protected method that has
    /// not been explicitly declared virtual on the original class declaration.
    /// </summary>
    [Test]
    public void FailOnNonVirtualProtectedMethod()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ProtectedReturnsNullNewsFeedManager));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        Assert.Throws<ObjectCreationException>(() => factory.GetObject("manager"));
    }

    /// <summary>
    /// Tests that one cannot (obviously) method inject a method with a void
    /// return type.
    /// </summary>
    [Test]
    public void FailOnMethodWithVoidReturnType()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(ReturnsVoidNewsFeedManager));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        Assert.Throws<ObjectCreationException>(() => factory.GetObject("manager"));
    }

    /// <summary>
    /// Lookup methods cannot accept any arguments (replace methods can though).
    /// </summary>
    [Test]
    public void FailOnLookupMethodThatHasArguments()
    {
        RootObjectDefinition feedDef = new RootObjectDefinition(typeof(NewsFeed));
        feedDef.IsSingleton = false;
        feedDef.PropertyValues.Add("name", "Bingo");

        RootObjectDefinition managerDef = new RootObjectDefinition(typeof(NewsFeedManagerWithLookupMethodThatTakesArguments));
        managerDef.MethodOverrides.Add(new LookupMethodOverride("CreateNewsFeed", "feed"));

        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterObjectDefinition("manager", managerDef);
        factory.RegisterObjectDefinition("feed", feedDef);
        Assert.Throws<ObjectCreationException>(() => factory.GetObject("manager"));
    }
}

public interface INewsFeedManager
{
    NewsFeed CreateNewsFeed();
}

public class ReturnsNullNewsFeedManager : INewsFeedManager
{
    private string name;

    public ReturnsNullNewsFeedManager()
    {
    }

    public ReturnsNullNewsFeedManager(string name)
    {
        this.name = name;
    }

    public virtual NewsFeed CreateNewsFeed()
    {
        return null;
    }

    public string Name
    {
        get { return name; }
    }
}

public sealed class SealedReturnsNullNewsFeedManager : INewsFeedManager
{
    public NewsFeed CreateNewsFeed()
    {
        return null;
    }
}

public class ProtectedReturnsNullNewsFeedManager
{
    public NewsFeed GrabNewsFeed()
    {
        return CreateNewsFeed();
    }

    protected NewsFeed CreateNewsFeed()
    {
        return null;
    }
}

public class ProtectedReturnsNullNewsFeedManagerWithVirtualMethod
{
    public NewsFeed GrabNewsFeed()
    {
        return CreateNewsFeed();
    }

    protected virtual NewsFeed CreateNewsFeed()
    {
        return null;
    }
}

/// <summary>
/// Just why anyone would want to do method injection on a method with a
/// void return type is a question best left for another (earlier) night.
/// </summary>
public class ReturnsVoidNewsFeedManager
{
    public virtual void CreateNewsFeed()
    {
    }
}

public class NewsFeedManagerWithLookupMethodThatTakesArguments
{
    public virtual NewsFeed CreateNewsFeed(string foo, int bar)
    {
        return null;
    }
}

public class NewsFeedManagerThatReturnsVoid
{
    public virtual void DoSomething()
    {
    }
}

public class DoNothingReplacer : IMethodReplacer
{
    public object Implement(object target, MethodInfo method, params object[] arguments)
    {
        return null;
    }
}

public class NewsFeedManagerWith_Replace_MethodThatTakesArguments
{
    public virtual NewsFeed CreateNewsFeed(string headline)
    {
        throw new NotImplementedException();
    }
}

public abstract class AbstractNewsFeedManager : INewsFeedManager
{
    public abstract NewsFeed CreateNewsFeed();
}

public sealed class NewsFeedFactory : IMethodReplacer
{
    public const string DefaultName = "All The News That's Fit To Print";

    public object Implement(object target, MethodInfo method, params object[] arguments)
    {
        if (arguments != null && arguments.Length > 0)
        {
            string headline = (string) arguments[0];
            return new NewsFeed(headline);
        }

        return new NewsFeed(DefaultName);
    }
}

public sealed class NewsFeed
{
    private string name;

    public NewsFeed()
    {
    }

    public NewsFeed(string name)
    {
        this.name = name;
    }

    public string Name
    {
        get { return name; }
        set { name = value; }
    }
}

public class InParameterGreeter
{
    public virtual string Greet(in int number) => "original";
}

public class FirstArgumentReplacer : IMethodReplacer
{
    public object Implement(object target, MethodInfo method, object[] arguments) => "replaced " + arguments[0];
}

public interface ITestObjectFactory
{
    ITestObject CreateTestObject();
}

public class TestObjectAndNewsFeedFactory : ITestObjectFactory, INewsFeedManager
{
    public virtual ITestObject CreateTestObject()
    {
        throw new NotImplementedException();
    }

    public virtual NewsFeed CreateNewsFeed()
    {
        throw new NotImplementedException();
    }
}
