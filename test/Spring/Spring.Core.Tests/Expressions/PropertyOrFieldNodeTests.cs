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

using NUnit.Framework;
using Spring.Core;
using Spring.Core.TypeResolution;
using Spring.Objects;

namespace Spring.Expressions;

/// <summary>
/// Tests the behavior of PropertyOrFieldNode expression node
/// </summary>
/// <author>Erich Eichinger</author>
[TestFixture]
public class PropertyOrFieldNodeTests
{
    private class BaseClass
    {
        private ITestObject objectProp;

        public string StringProp { get { return "BaseStringProp"; } }
        public ITestObject ObjectProp { get { return objectProp; } set { objectProp = value; } }
    }

    private class DerivedClass : BaseClass
    {
        public new DateTime StringProp { get { return new DateTime(2008, 1, 1); } }
    }

    [Test]
    public void UseMostSpecificOverride()
    {
        PropertyOrFieldNode pofNode = new PropertyOrFieldNode();
        pofNode.Text = "StringProp";

        Assert.That(((IExpression) pofNode).GetValue(new DerivedClass()), Is.EqualTo(new DateTime(2008, 1, 1)));
    }

    [Test]
    public void TakesTheEnumValueOfTheContextOfEachCall()
    {
        AssertEveryCall("Red",
            (Color.Green, Color.Red),
            (Signal.Go, Signal.Red),
            (Color.Green, Color.Red));
    }

    [Test]
    public void ChangesBetweenAnEnumAndAProperty()
    {
        var palette = new Palette();

        AssertEveryCall("Red", (Color.Green, Color.Red), (palette, "crimson"), (Color.Green, Color.Red), (palette, "crimson"));
        AssertEveryCall("Red", (palette, "crimson"), (Color.Green, Color.Red));
    }

    [Test]
    public void ChangesBetweenATypeAndAProperty()
    {
        var clock = new Clock();

        AssertEveryCall("DateTime", (null, typeof(DateTime)), (clock, "noon"), (new object(), typeof(DateTime)), (clock, "noon"));
        AssertEveryCall("DateTime", (clock, "noon"), (null, typeof(DateTime)));
    }

    [Test]
    public void ChangesBetweenAnExpandoObjectAndAProperty()
    {
        var named = new Named();
        IDictionary<string, object> expando = new System.Dynamic.ExpandoObject();
        expando["Name"] = "expando";

        AssertEveryCall("Name", (expando, "expando"), (named, "property"), (expando, "expando"));
        AssertEveryCall("Name", (named, "property"), (expando, "expando"));
    }

    [Test]
    public void ChangesBetweenADynamicObjectAndAProperty()
    {
        var named = new Named();
        var bag = new Bag();

        AssertEveryCall("Name", (bag, "dynamic"), (named, "property"), (bag, "dynamic"));
        AssertEveryCall("Name", (named, "property"), (bag, "dynamic"));
    }

    [Test]
    public void TellsATypeFromAnObjectOfThatType()
    {
        var expression = Expression.Parse("FullName");

        Assert.That(expression.GetValue(typeof(Clock)), Is.EqualTo(typeof(Clock).FullName));
        Assert.That(() => expression.GetValue(new Clock()), Throws.TypeOf<InvalidPropertyException>());
    }

    [Test]
    public void ResolvesATypeNameOnce()
    {
        TypeRegistry.RegisterType("ResolvedOnce", typeof(Clock));
        var expression = Expression.Parse("ResolvedOnce");
        Assert.That(expression.GetValue(null), Is.EqualTo(typeof(Clock)));

        TypeRegistry.RegisterType("ResolvedOnce", typeof(Palette));

        Assert.That(expression.GetValue(null), Is.EqualTo(typeof(Clock)));
        Assert.That(expression.GetValue(new object()), Is.EqualTo(typeof(Clock)));
    }

    private static void AssertEveryCall(string text, params (object Context, object Expected)[] calls)
    {
        var expression = Expression.Parse(text);

        foreach (var (context, expected) in calls)
        {
            Assert.That(expression.GetValue(context), Is.EqualTo(expected), $"{text} on {context ?? "null"}");
        }
    }

    private enum Color
    {
        Red,
        Green
    }

    private enum Signal
    {
        Go,
        Red
    }

    private sealed class Palette
    {
        public string Red => "crimson";
    }

    private sealed class Clock
    {
        public string DateTime => "noon";
    }

    private sealed class Named
    {
        public string Name => "property";
    }

    private sealed class Bag : System.Dynamic.DynamicObject
    {
        public override bool TryGetMember(System.Dynamic.GetMemberBinder binder, out object result)
        {
            result = "dynamic";
            return true;
        }
    }

#if !NETCOREAPP
        [Test]
        public void CanSetTransparentProxy()
        {
            PropertyOrFieldNode pofNode = new PropertyOrFieldNode();
            pofNode.Text = "ObjectProp";

            BaseClass ouc = new BaseClass();
            TestTransparentProxyFactory tpf = new TestTransparentProxyFactory(null, typeof(ITestObject), null);
            object tpo = tpf.GetTransparentProxy();
        Assert.That(tpo is ITestObject, Is.True);
            ITestObject itpo = tpo as ITestObject;
        Assert.That(itpo, Is.Not.Null);
            pofNode.SetValue( ouc, null, itpo);
        Assert.That(ouc.ObjectProp, Is.SameAs(tpo));
        }
#endif
}
