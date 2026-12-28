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
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Spring.Objects.Factory.Attributes;

/// <summary>
/// What [Qualifier] finds when the candidates come from methods, and when they have no qualifier.
/// </summary>
[TestFixture]
public class QualifierCandidateTests
{
    [TestCase(typeof(QualifiedMethods), TestName = "Qualifier_Of_The_Method")]
    [TestCase(typeof(QualifiedReturnTypes), TestName = "Qualifier_Of_The_Return_Type")]
    [TestCase(typeof(QualifiedMethodsAndReturnTypes), TestName = "Qualifier_Of_The_Method_Comes_Before_That_Of_The_Return_Type")]
    [TestCase(typeof(NamedMethods), TestName = "Name_Of_The_Method")]
    [TestCase(typeof(NamedByAlias), TestName = "Alias_Of_The_Method")]
    public void FindsAnObjectOfAMethod(Type configuration)
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(configuration);

        Assert.That(Autowire<NeedsInvoice>(context).Payments.Name, Is.EqualTo("the invoice"));
    }

    [Test]
    public void FindsAnObjectOfAMethodInXml()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(Nothing));
        context.RegisterObjectDefinition("factory", new RootObjectDefinition(typeof(PaymentFactory)));
        context.RegisterObjectDefinition("one", new RootObjectDefinition(typeof(PaymentFactory)) { FactoryMethodName = "CreateCard" });
        context.RegisterObjectDefinition("two", new RootObjectDefinition { FactoryObjectName = "factory", FactoryMethodName = "CreateInvoice" });
        context.Refresh();

        Assert.That(Autowire<NeedsInvoice>(context).Payments.Name, Is.EqualTo("the invoice"));
    }

    [Test]
    public void FindsAnObjectByItsName()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(Nothing));
        context.RegisterObjectDefinition("card", PaymentsWithName("the card"));
        context.RegisterObjectDefinition("invoice", PaymentsWithName("the invoice"));
        context.Refresh();

        Assert.That(Autowire<NeedsInvoice>(context).Payments.Name, Is.EqualTo("the invoice"));
    }

    [TestCase(typeof(CardNamedInvoice), TestName = "Name_Does_Not_Count_With_Another_Qualifier_On_The_Method")]
    [TestCase(typeof(CardTypeNamedInvoice), TestName = "Name_Does_Not_Count_With_Another_Qualifier_On_The_Return_Type")]
    [TestCase(typeof(DialectNamedInvoice), TestName = "Name_Does_Not_Count_With_A_Qualifier_Of_Another_Type")]
    [TestCase(typeof(UpperCaseName), TestName = "Name_With_Other_Upper_And_Lower_Case_Does_Not_Count")]
    public void FindsNothing(Type configuration)
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(configuration);

        Assert.That(Autowire<NeedsInvoice>(context).Payments, Is.Null);
    }

    [Test]
    public void NameDoesNotCountWithAnotherQualifierInTheDefinition()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(Nothing));
        RootObjectDefinition definition = PaymentsWithName("the card");
        definition.AddQualifier(new AutowireCandidateQualifier(typeof(QualifierAttribute), "card"));
        context.RegisterObjectDefinition("invoice", definition);
        context.Refresh();

        Assert.That(Autowire<NeedsInvoice>(context).Payments, Is.Null);
    }

    [Test]
    public void ComparesThePropertiesOfAnotherQualifier()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(Dialects));

        Assert.That(Autowire<NeedsItalian>(context).Payments.Name, Is.EqualTo("italian"));
    }

    [Test]
    public void ObjectWithTheQualifierAndObjectWithTheNameAreTwo()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(QualifierAndName));

        Assert.That(Autowire<NeedsAllInvoices>(context).Payments.Select(payments => payments.Name), Is.EquivalentTo(new[] { "by qualifier", "by name" }));
        Assert.That(() => Autowire<NeedsInvoice>(context), Throws.TypeOf<ObjectCreationException>()
            .With.InnerException.InnerException.Message.Contains("expected single matching object but found 2"));
    }

    /// <summary>
    /// A property without a value says nothing about a candidate that has no qualifier.
    /// </summary>
    [TestCase(typeof(NeedsNullValue), TestName = "Qualifier_With_Null")]
    [TestCase(typeof(NeedsUnnamed), TestName = "Derived_Qualifier_That_Gives_Null_To_The_Base")]
    [TestCase(typeof(NeedsGenre), TestName = "Registered_Attribute_Whose_Property_Is_Not_Set")]
    public void NullDoesNotFitAnObjectWithoutQualifier(Type consumer)
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(Nothing));
        RegisterGenre(context);
        context.RegisterObjectDefinition("unrelated", PaymentsWithName("unrelated"));
        context.RegisterObjectDefinition("consumer", new RootObjectDefinition(consumer));

        Assert.That(((INeedsPayments) context.GetObject("consumer")).Payments, Is.Null);
    }

    [Test]
    public void NullFitsNullInTheSameQualifier()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(NullQualifiers));
        RegisterGenre(context);

        Assert.That(Autowire<NeedsNullValue>(context).Payments.Name, Is.EqualTo("null value"));
        Assert.That(Autowire<NeedsUnnamed>(context).Payments.Name, Is.EqualTo("unnamed"));
        Assert.That(Autowire<NeedsGenre>(context).Payments.Name, Is.EqualTo("genre"));
    }

    [Test]
    public void NameFitsAQualifierWithAnotherPropertyThatIsNotSet()
    {
        using CodeConfigApplicationContext context = ConfigurationClassStarter.Start(typeof(NamedMethods));

        Assert.That(Autowire<NeedsInvoiceDialect>(context).Payments.Name, Is.EqualTo("the invoice"));
    }

    [TestCase("", null, TestName = "Overload_Without_The_Qualifier")]
    [TestCase("<constructor-arg value='with one argument'/>", "with one argument", TestName = "Overload_With_The_Qualifier")]
    [TestCase("<constructor-arg value='a'/><constructor-arg value='b'/>", null, TestName = "Overloads_That_Only_The_Type_Of_The_Arguments_Tells_Apart")]
    [TestCase("<constructor-arg value='a'/><constructor-arg value='b'/><constructor-arg value='c'/>", "abc", TestName = "Overloads_That_All_Have_The_Qualifier")]
    public void QualifierCountsForTheOverloadOfTheDefinition(string arguments, string expected)
    {
        foreach (string factory in new[] { $"type='{typeof(Overloads).AssemblyQualifiedName}' factory-method='CreateStatic'", "factory-object='factory' factory-method='Create'" })
        {
            using CodeConfigApplicationContext context = ConfigurationClassStarter.Create(typeof(Nothing));
            new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource($"""
                <objects xmlns='http://www.springframework.net'>
                  <object id='factory' type='{typeof(Overloads).AssemblyQualifiedName}'/>
                  <object id='payments' {factory}>{arguments}</object>
                </objects>
                """));
            context.Refresh();

            Assert.That(context.GetObject("payments"), Is.InstanceOf<IPayments>());
            Assert.That(Autowire<NeedsInvoice>(context).Payments?.Name, Is.EqualTo(expected), factory);
        }
    }

    private static void RegisterGenre(CodeConfigApplicationContext context)
    {
        var factory = (DefaultListableObjectFactory) context.ObjectFactory;
        ((QualifierAnnotationAutowireCandidateResolver) factory.AutowireCandidateResolver).AddQualifierType(typeof(GenreAttribute));
    }

    private static T Autowire<T>(CodeConfigApplicationContext context)
    {
        context.RegisterObjectDefinition("consumer" + typeof(T).Name, new RootObjectDefinition(typeof(T)));
        return context.GetObject<T>("consumer" + typeof(T).Name);
    }

    private static RootObjectDefinition PaymentsWithName(string name)
    {
        var definition = new RootObjectDefinition(typeof(Payments));
        definition.ConstructorArgumentValues.AddGenericArgumentValue(name);
        return definition;
    }

    public class DialectAttribute : QualifierAttribute
    {
        public DialectAttribute()
        {
        }

        public DialectAttribute(string value) : base(value)
        {
        }

        public string Language { get; set; }
    }

    public class UnnamedAttribute() : QualifierAttribute(null);

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
    public class GenreAttribute : Attribute
    {
        public string Name { get; set; }
    }

    public interface IPayments
    {
        string Name { get; }
    }

    public class Payments(string name) : IPayments
    {
        public string Name => name;
    }

    [Qualifier("card")]
    public class CardPayments(string name) : Payments(name);

    [Qualifier("invoice")]
    public class InvoicePayments(string name) : Payments(name);

    public class PaymentFactory
    {
        [Qualifier("card")]
        public static IPayments CreateCard() => new Payments("the card");

        [Qualifier("invoice")]
        public IPayments CreateInvoice() => new Payments("the invoice");
    }

    public class Overloads
    {
        public IPayments Create() => new Payments("without argument");

        [Qualifier("invoice")]
        public IPayments Create(string name) => new Payments(name);

        [Qualifier("invoice")]
        public IPayments Create(string first, string second) => new Payments(first + second);

        public IPayments Create(string first, object second) => new Payments(first + second);

        [Qualifier("invoice")]
        public IPayments Create(string first, string second, string third) => new Payments(first + second + third);

        [Qualifier("invoice")]
        public IPayments Create(string first, string second, object third) => new Payments(first + second + third);

        public static IPayments CreateStatic() => new Overloads().Create();

        [Qualifier("invoice")]
        public static IPayments CreateStatic(string name) => new Overloads().Create(name);

        [Qualifier("invoice")]
        public static IPayments CreateStatic(string first, string second) => new Overloads().Create(first, second);

        public static IPayments CreateStatic(string first, object second) => new Overloads().Create(first, second);

        [Qualifier("invoice")]
        public static IPayments CreateStatic(string first, string second, string third) => new Overloads().Create(first, second, third);

        [Qualifier("invoice")]
        public static IPayments CreateStatic(string first, string second, object third) => new Overloads().Create(first, second, third);
    }

    public interface INeedsPayments
    {
        IPayments Payments { get; }
    }

    public class NeedsNullValue : INeedsPayments
    {
        [Autowired(Required = false), Qualifier(null)]
        public IPayments Payments { get; set; }
    }

    public class NeedsUnnamed : INeedsPayments
    {
        [Autowired(Required = false), Unnamed]
        public IPayments Payments { get; set; }
    }

    public class NeedsGenre : INeedsPayments
    {
        [Autowired(Required = false), Genre]
        public IPayments Payments { get; set; }
    }

    public class NeedsInvoiceDialect
    {
        [Autowired(Required = false), Dialect("invoice")]
        public IPayments Payments { get; set; }
    }

    public class NeedsInvoice
    {
        [Autowired(Required = false), Qualifier("invoice")]
        public IPayments Payments { get; set; }
    }

    public class NeedsAllInvoices
    {
        [Autowired, Qualifier("invoice")]
        public IList<IPayments> Payments { get; set; }
    }

    public class NeedsItalian
    {
        [Autowired(Required = false), Dialect(Language = "Italian")]
        public IPayments Payments { get; set; }
    }

    [Configuration]
    public abstract class Nothing;

    [Configuration]
    public abstract class NullQualifiers
    {
        [ObjectDef]
        public virtual IPayments None() => new Payments("none");

        [ObjectDef, Qualifier(null)]
        public virtual IPayments NullValue() => new Payments("null value");

        [ObjectDef, Unnamed]
        public virtual IPayments Unnamed() => new Payments("unnamed");

        [ObjectDef, Genre]
        public virtual IPayments Genre() => new Payments("genre");
    }

    [Configuration]
    public abstract class QualifiedMethods
    {
        [ObjectDef, Qualifier("card")]
        public virtual IPayments One() => new Payments("the card");

        [ObjectDef, Qualifier("invoice")]
        public virtual IPayments Two() => new Payments("the invoice");
    }

    [Configuration]
    public abstract class QualifiedReturnTypes
    {
        [ObjectDef]
        public virtual CardPayments One() => new("the card");

        [ObjectDef]
        public virtual InvoicePayments Two() => new("the invoice");
    }

    [Configuration]
    public abstract class QualifiedMethodsAndReturnTypes
    {
        [ObjectDef, Qualifier("card")]
        public virtual InvoicePayments One() => new("the card");

        [ObjectDef, Qualifier("invoice")]
        public virtual CardPayments Two() => new("the invoice");
    }

    [Configuration]
    public abstract class NamedMethods
    {
        [ObjectDef]
        public virtual IPayments card() => new Payments("the card");

        [ObjectDef]
        public virtual IPayments invoice() => new Payments("the invoice");
    }

    [Configuration]
    public abstract class NamedByAlias
    {
        [ObjectDef]
        public virtual IPayments One() => new Payments("the card");

        [ObjectDef(Names = "invoice")]
        public virtual IPayments Two() => new Payments("the invoice");
    }

    [Configuration]
    public abstract class CardNamedInvoice
    {
        [ObjectDef, Qualifier("card")]
        public virtual IPayments invoice() => new Payments("the card");
    }

    [Configuration]
    public abstract class CardTypeNamedInvoice
    {
        [ObjectDef]
        public virtual CardPayments invoice() => new("the card");
    }

    [Configuration]
    public abstract class DialectNamedInvoice
    {
        [ObjectDef, Dialect(Language = "Italian")]
        public virtual IPayments invoice() => new Payments("italian");
    }

    [Configuration]
    public abstract class UpperCaseName
    {
        [ObjectDef]
        public virtual IPayments Invoice() => new Payments("the invoice");
    }

    [Configuration]
    public abstract class Dialects
    {
        [ObjectDef]
        public virtual IPayments None() => new Payments("none");

        [ObjectDef, Dialect(Language = "English")]
        public virtual IPayments English() => new Payments("english");

        [ObjectDef, Dialect(Language = "Italian")]
        public virtual IPayments Italian() => new Payments("italian");
    }

    [Configuration]
    public abstract class QualifierAndName
    {
        [ObjectDef, Qualifier("invoice")]
        public virtual IPayments One() => new Payments("by qualifier");

        [ObjectDef]
        public virtual IPayments invoice() => new Payments("by name");
    }
}
