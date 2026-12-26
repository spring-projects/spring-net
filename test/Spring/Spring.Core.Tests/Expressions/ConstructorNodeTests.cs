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

using System.Collections;
using NUnit.Framework;

namespace Spring.Expressions;

/// <summary>
///
/// </summary>
/// <author>Erich Eichinger</author>
[TestFixture]
public class ConstructorNodeTests
{
    public class PublicTestClass
    {
        public string _s;
        public int _i;

        public PublicTestClass(string s)
            : this(s, -1)
        {
        }

        protected PublicTestClass(string s, int i)
        {
            _s = s;
            _i = i;
        }
    }

    private class PrivateTestClass : PublicTestClass
    {
        private PrivateTestClass(string s, int i)
            : base(s, i)
        {
        }
    }

    [Test]
    public void CanCreatePublicInstance()
    {
        ConstructorNode ctorNode = new ConstructorNode(typeof(PublicTestClass));
        StringLiteralNode sNode = new StringLiteralNode("theValue");
        ctorNode.AddArgument(sNode);

        PublicTestClass instance = (PublicTestClass) ((IExpression) ctorNode).GetValue();
        Assert.That(instance._s, Is.EqualTo(sNode.Text));
        Assert.That(instance._i, Is.EqualTo(-1));
    }

    [Test]
    public void CanCreatePublicInstanceWithNonPublicConstructor()
    {
        ConstructorNode ctorNode = new ConstructorNode();
        ctorNode.Text = typeof(PublicTestClass).FullName;
        StringLiteralNode sNode = new StringLiteralNode();
        sNode.Text = "theValue2";
        ctorNode.addChild(sNode);
        IntLiteralNode iNode = new IntLiteralNode();
        iNode.Text = "2";
        ctorNode.addChild(iNode);

        PublicTestClass instance = (PublicTestClass) ((IExpression) ctorNode).GetValue();
        Assert.That(instance._s, Is.EqualTo(sNode.Text));
        Assert.That(instance._i, Is.EqualTo(2));
    }

    [Test]
    public void CanCreateNonPublicInstanceWithNonPublicConstructor()
    {
        ConstructorNode ctorNode = new ConstructorNode();
        ctorNode.Text = typeof(PrivateTestClass).FullName;
        StringLiteralNode sNode = new StringLiteralNode();
        sNode.Text = "theValue3";
        ctorNode.addChild(sNode);
        IntLiteralNode iNode = new IntLiteralNode();
        iNode.Text = "3";
        ctorNode.addChild(iNode);

        PublicTestClass instance = (PublicTestClass) ((IExpression) ctorNode).GetValue();
        Assert.That(instance._s, Is.EqualTo(sNode.Text));
        Assert.That(instance._i, Is.EqualTo(3));
    }

    public class Overloaded
    {
        public Overloaded(int value) => Chosen = "int";

        public Overloaded(string value) => Chosen = "string";

        public Overloaded(Uri value) => Chosen = "uri";

        public string Chosen { get; }

        public string Label { get; set; }
    }

    [Test]
    public void ChoosesTheConstructorByTheArgumentTypesOfEachCall()
    {
        var ctorNode = new ConstructorNode(typeof(Overloaded));
        ctorNode.AddArgument(new VariableNode { Text = "x" });
        var label = new NamedArgumentNode { Text = "Label" };
        label.addChild(new StringLiteralNode { Text = "tea" });
        ctorNode.addChild(label);

        foreach (var (value, expected) in new (object, string)[] { (1, "int"), ("one", "string"), (new Uri("urn:one"), "uri"), (2, "int") })
        {
            var instance = (Overloaded) ((IExpression) ctorNode).GetValue(null, new Dictionary<string, object> { ["x"] = value });

            Assert.That(instance.Chosen, Is.EqualTo(expected));
            Assert.That(instance.Label, Is.EqualTo("tea"));
        }
    }

    [Test]
    public void ThreadsThatShareANodeUseTheConstructorForTheirOwnArgument()
    {
        var ctorNode = new ConstructorNode(typeof(Overloaded));
        ctorNode.AddArgument(new VariableNode { Text = "x" });
        var wrong = 0;

        Parallel.For(0, 100_000, i =>
        {
            var (value, expected) = i % 2 == 0 ? ((object) i, "int") : ("text", "string");
            var instance = (Overloaded) ((IExpression) ctorNode).GetValue(null, new Dictionary<string, object> { ["x"] = value });
            if (instance.Chosen != expected)
            {
                Interlocked.Increment(ref wrong);
            }
        });

        Assert.That(wrong, Is.Zero);
    }

    [Test]
    public void ConvertsForTheConstructorOfTheCallBefore()
    {
        var ctorNode = NodeWithArgument(typeof(Price));

        foreach (var (value, expected) in new (object, decimal)[] { (1.5m, 1.5m), (2, 2m), (3.5, 3.5m) })
        {
            Assert.That(((Price) Create(ctorNode, value)).Amount, Is.EqualTo(expected));
        }
    }

    [Test]
    public void TakesTheConstructorOfTheCallBeforeWhenSeveralFit()
    {
        var ctorNode = NodeWithArgument(typeof(Either));

        Assert.That(((Either) Create(ctorNode, new List<int>())).Chosen, Is.EqualTo("enumerable"));
        Assert.That(((Either) Create(ctorNode, "text")).Chosen, Is.EqualTo("enumerable"));
    }

    [Test]
    public void ReportsAnArgumentThatNoConstructorCanTake()
    {
        var ctorNode = NodeWithArgument(typeof(Price));
        Create(ctorNode, 1.5m);

        Assert.That(() => Create(ctorNode, "text"), Throws.ArgumentException.With.Message.Contains("does not exist"));
    }

    private static ConstructorNode NodeWithArgument(Type type)
    {
        var ctorNode = new ConstructorNode(type);
        ctorNode.AddArgument(new VariableNode { Text = "x" });
        return ctorNode;
    }

    private static object Create(IExpression ctorNode, object argument) =>
        ctorNode.GetValue(null, new Dictionary<string, object> { ["x"] = argument });

    public class Price
    {
        public Price(decimal amount) => Amount = amount;

        public decimal Amount { get; }
    }

    public class Either
    {
        public Either(IEnumerable value) => Chosen = "enumerable";

        public Either(IComparable value) => Chosen = "comparable";

        public string Chosen { get; }
    }

    // neither null nor the types alone decide between the constructors for string and Uri
    [Test]
    public void PassesNullToTheConstructorOfTheCallBefore()
    {
        var ctorNode = new ConstructorNode(typeof(Overloaded));
        ctorNode.AddArgument(new VariableNode { Text = "x" });

        foreach (var value in new[] { "one", null, "two", null })
        {
            var instance = (Overloaded) ((IExpression) ctorNode).GetValue(null, new Dictionary<string, object> { ["x"] = value });

            Assert.That(instance.Chosen, Is.EqualTo("string"));
        }
    }
}
