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
using Spring.Core.IO;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Spring.Objects.Factory.Attributes;

/// <summary>
/// The container has no definition under the name of an inner object, and several inner objects can have the same name.
/// </summary>
[TestFixture]
public class InnerObjectLifecycleTests
{
    [TestCase("<object type='{0}'/>")]
    [TestCase("<object id='part' type='{0}'/>")]
    [TestCase("<object id='part' type='{0}' singleton='false'/>")]
    public void MethodsWithAttributesAreCalled(string inner)
    {
        foreach (Type type in new[] { typeof(Part), typeof(DerivedPart), typeof(DisposablePart) })
        {
            Outer outer;
            using (GenericApplicationContext context = Load($"<property name='Part'>{string.Format(inner, type.FullName)}</property>"))
            {
                outer = (Outer) context.GetObject("outer");
                Assert.That(outer.Part.Calls, Is.EqualTo(new[] { "start" }), type.Name);
            }

            string[] expected = type == typeof(DisposablePart) ? new[] { "start", "end", "dispose" } : new[] { "start", "end" };
            Assert.That(outer.Part.Calls, Is.EqualTo(expected), type.Name);
        }
    }

    [Test]
    public void DestroyMethodIsCalled()
    {
        Outer outer;
        using (GenericApplicationContext context = Load($"<property name='Part'><object type='{typeof(Part).FullName}' destroy-method='Close'/></property>"))
        {
            outer = (Outer) context.GetObject("outer");
        }

        Assert.That(outer.Part.Calls, Is.EqualTo(new[] { "start", "end", "close" }));
    }

    [Test]
    public void InnerObjectOfAPrototypeIsNotDestroyed()
    {
        Outer outer;
        using (GenericApplicationContext context = Load($"<property name='Part'><object type='{typeof(Part).FullName}' destroy-method='Close'/></property>", "singleton='false'"))
        {
            outer = (Outer) context.GetObject("outer");
        }

        Assert.That(outer.Part.Calls, Is.EqualTo(new[] { "start" }));
    }

    [Test]
    public void EachTypeHasItsOwnMethodsUnderTheSameName()
    {
        // Without a name of their own, all of them are called "(inner object)".
        List<Part> parts = new List<Part>();
        using (GenericApplicationContext context = new GenericApplicationContext())
        {
            context.RegisterObjectDefinition("processor", new RootObjectDefinition(typeof(InitDestroyAttributeObjectPostProcessor)));
            foreach (Type type in new[] { typeof(PartWithoutMethods), typeof(Part), typeof(OtherPart), typeof(Part) })
            {
                RootObjectDefinition outer = new RootObjectDefinition(typeof(Outer));
                outer.PropertyValues.Add("Part", new RootObjectDefinition(type));
                context.RegisterObjectDefinition("outer" + parts.Count, outer);
                parts.Add(null);
            }

            context.Refresh();
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i] = ((Outer) context.GetObject("outer" + i)).Part;
            }
        }

        Assert.That(parts.Select(part => string.Join(",", part.Calls)), Is.EqualTo(new[] { "", "start,end", "begin,finish", "start,end" }));
    }

    private static GenericApplicationContext Load(string content, string attributes = "")
    {
        GenericApplicationContext context = new GenericApplicationContext();
        new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource(
            $"""
             <objects xmlns="http://www.springframework.net">
               <object type="{typeof(InitDestroyAttributeObjectPostProcessor).FullName}"/>
               <object id="outer" type="{typeof(Outer).FullName}" {attributes}>{content}</object>
             </objects>
             """));
        context.Refresh();
        return context;
    }

    public class Outer
    {
        public Part Part { get; set; }
    }

    public class PartWithoutMethods : Part
    {
        public override void Start()
        {
        }

        public override void End()
        {
        }
    }

    public class Part
    {
        public List<string> Calls { get; } = new List<string>();

        [PostConstruct]
        public virtual void Start() => Calls.Add("start");

        [PreDestroy]
        public virtual void End() => Calls.Add("end");

        public void Close() => Calls.Add("close");
    }

    public class DerivedPart : Part
    {
    }

    public class DisposablePart : Part, IDisposable
    {
        public void Dispose() => Calls.Add("dispose");
    }

    public class OtherPart : PartWithoutMethods
    {
        [PostConstruct]
        public void Begin() => Calls.Add("begin");

        [PreDestroy]
        public void Finish() => Calls.Add("finish");
    }
}
