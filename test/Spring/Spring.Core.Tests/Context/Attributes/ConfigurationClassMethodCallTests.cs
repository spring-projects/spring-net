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

using NUnit.Framework;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Support;

namespace Spring.Context.Attributes;

/// <summary>
/// What one [ObjectDef] method gets when it calls another one.
/// </summary>
[TestFixture]
public class ConfigurationClassMethodCallTests
{
    [Test]
    public void CallOfAFactoryObjectMethodGivesTheFactory()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryConfiguration));

        object[] results = context.GetObject<Results>("SingletonResults").Items;

        Assert.That(results, Is.All.InstanceOf<WidgetFactory>());
        Assert.That(results, Is.All.SameAs(context.GetObject("&Widget")));
        Assert.That(context.GetObject("Widget"), Is.InstanceOf<Widget>());
    }

    [Test]
    public void ReturnTypeCanBeAnInterfaceOfAFactoryObject()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryConfiguration));

        object[] results = context.GetObject<Results>("InterfaceResults").Items;

        Assert.That(results[0], Is.SameAs(context.GetObject("&AsFactoryObject")));
        Assert.That(results[1], Is.SameAs(context.GetObject("&AsDerivedInterface")));
    }

    [Test]
    public void CallOfAPrototypeFactoryObjectMethodGivesANewFactory()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryConfiguration));

        object[] results = context.GetObject<Results>("PrototypeResults").Items;

        Assert.That(results, Is.All.InstanceOf<WidgetFactory>());
        Assert.That(results[0], Is.Not.SameAs(results[1]));
    }

    [Test]
    public void PrototypeFactoryObjectCanBeRequestedByItsName()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryConfiguration));

        Assert.That(context.GetObject("&PrototypeWidget"), Is.InstanceOf<WidgetFactory>());
    }

    [Test]
    public void CallOfAMethodWithAnotherReturnTypeGivesTheProduct()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(FactoryConfiguration));

        Assert.That(context.GetObject<Results>("ObjectResults").Items[0], Is.InstanceOf<Widget>());
    }

    [Test]
    public void ObjectOfAnotherTypeIsAnInvalidCast()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(ReplacedConfiguration));
        context.RegisterObjectDefinition("Widget", new RootObjectDefinition(typeof(Version)));

        Exception exception = Assert.Catch(context.Refresh);

        Assert.That(exception.GetBaseException(), Is.TypeOf<InvalidCastException>()
            .With.Message.Contains("ReplacedConfiguration.Widget()")
            .And.Message.Contains("'Widget'")
            .And.Message.Contains(typeof(Version).FullName)
            .And.Message.Contains(typeof(Widget).FullName));
    }

    /// <summary>
    /// The container replaces every virtual method, also one that isn't an [ObjectDef] method.
    /// </summary>
    [TestCase("UsesReferenceToValue", 42)]
    [TestCase("UsesReferenceToObject", "text")]
    [TestCase("UsesPointer", 7)]
    [TestCase("UsesSpan", 3)]
    public void OtherMethodsCanReturnWhatIsNoObject(string name, object expected)
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(ReferenceConfiguration));

        Assert.That(context.GetObject<Results>(name).Items, Is.EqualTo(new[] { expected }));
    }

    [Test]
    public void ObjectDefMethodThatReturnsAReferenceIsAnInvalidCast()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(ReferenceObjectDefConfiguration));
        context.RegisterObjectDefinition("Widget", new RootObjectDefinition(typeof(Widget)));

        Exception exception = Assert.Catch(context.Refresh);

        Assert.That(exception.GetBaseException(), Is.TypeOf<InvalidCastException>()
            .With.Message.Contains("ReferenceObjectDefConfiguration.Widget()"));
    }

    public class Widget;

    public interface IWidgetFactory : IFactoryObject;

    public class WidgetFactory : IWidgetFactory
    {
        public object GetObject() => new Widget();

        public Type ObjectType => typeof(Widget);

        public bool IsSingleton => true;
    }

    public class Results(params object[] items)
    {
        public object[] Items => items;
    }

    [Configuration]
    public abstract class FactoryConfiguration
    {
        [ObjectDef]
        public virtual WidgetFactory Widget() => new();

        [ObjectDef]
        public virtual IFactoryObject AsFactoryObject() => new WidgetFactory();

        [ObjectDef]
        public virtual IWidgetFactory AsDerivedInterface() => new WidgetFactory();

        [ObjectDef]
        public virtual object AsObject() => new WidgetFactory();

        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual WidgetFactory PrototypeWidget() => new();

        [ObjectDef]
        public virtual Results SingletonResults() => new(Widget(), Widget());

        [ObjectDef]
        public virtual Results InterfaceResults() => new(AsFactoryObject(), AsDerivedInterface());

        [ObjectDef]
        public virtual Results PrototypeResults() => new(PrototypeWidget(), PrototypeWidget());

        [ObjectDef]
        public virtual Results ObjectResults() => new(AsObject());
    }

    [Configuration]
    public abstract unsafe class ReferenceConfiguration
    {
        private readonly int[] _numbers = { 41, 1, 2 };
        private string _text = "text";

        public virtual ref int Number() => ref _numbers[0];

        public virtual ref string Text() => ref _text;

        public virtual int* Address() => (int*) 7;

        public virtual Span<int> Numbers() => _numbers;

        [ObjectDef]
        public virtual Results UsesReferenceToValue()
        {
            Number()++;
            return new Results(_numbers[0]);
        }

        [ObjectDef]
        public virtual Results UsesReferenceToObject() => new(Text());

        [ObjectDef]
        public virtual Results UsesPointer() => new((int) Address());

        [ObjectDef]
        public virtual Results UsesSpan() => new(Numbers().Length);
    }

    [Configuration]
    public abstract class ReferenceObjectDefConfiguration
    {
        private Widget _widget = new();

        [ObjectDef]
        public virtual ref Widget Widget() => ref _widget;

        [ObjectDef]
        public virtual Results UsesWidget() => new(Widget());
    }

    [Configuration]
    public abstract class ReplacedConfiguration
    {
        [ObjectDef]
        public virtual Widget Widget() => new();

        [ObjectDef]
        public virtual Results UsesWidget() => new(Widget());
    }
}
