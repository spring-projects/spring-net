/*
 * Copyright © 2010-2011 the original author or authors.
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
using System.Reflection;
using ComponentScan.ComponentsAttributeLoad;
using ComponentScan.Qualifier;
using ComponentScan.ScanComponentsAndAddToContext;
using Spring.Context.Attributes;
using Spring.Example.Scannable;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Support;
using Spring.Stereotype;

namespace Spring.Context.Support;

[TestFixture]
public class CodeConfigApplicationContextTests
{
    private CodeConfigApplicationContext context;
    private AssemblyObjectDefinitionScanner scanner;

    [SetUp]
    public void _TestSetup()
    {
        context = new CodeConfigApplicationContext();
        scanner = new AssemblyObjectDefinitionScanner();
    }

    [TearDown]
    public void TearDown()
    {
        context?.Dispose();
    }

    [Test]
    public void Can_Filter_For_Assembly_Based_On_Assembly_Metadata()
    {
        context.ScanWithAssemblyFilter(a => a.GetName().Name.StartsWith("Spring.Core."));
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 45);
    }

    [Test]
    public void Can_Filter_For_Assembly_Containing_Specific_Type_But_Having_NO_Definitions()
    {
        //specifically filter assemblies for one that we *know* will result in NO [Configuration] types in it
        context.ScanWithAssemblyFilter(assy => assy.GetTypes().Any(type => type.FullName.Contains(typeof(Spring.Core.IOrdered).Name)));
        context.Refresh();

        Assert.That(context.DefaultListableObjectFactory.ObjectDefinitionCount, Is.EqualTo(4));
    }

    [Test]
    public void Can_Filter_For_Assembly_Containing_Specific_Type()
    {
        context.ScanWithAssemblyFilter(assy => assy.GetTypes().Any(type => type.FullName.Contains(typeof(MarkerTypeForScannerToFind).Name)));
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 45);
    }

    [Test]
    public void Can_Filter_For_Specific_Type()
    {
        context.ScanWithTypeFilter(type => type.FullName.Contains(typeof(TheImportedConfigurationClass).Name));
        context.Refresh();

        Assert.That(context.DefaultListableObjectFactory.ObjectDefinitionCount, Is.EqualTo(8));
    }

    [Test]
    public void Can_Filter_For_Specific_Types_With_Compound_Predicate()
    {
        context.ScanWithTypeFilter(type => type.FullName.Contains(typeof(TheImportedConfigurationClass).Name) || type.FullName.Contains(typeof(TheConfigurationClass).Name));
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 19);
    }

    [Test]
    public void Can_Filter_For_Specific_Types_With_Multiple_Include_Filters()
    {
        scanner.WithIncludeFilter(type => type.FullName.Contains(typeof(TheImportedConfigurationClass).Name));
        scanner.WithIncludeFilter(type => type.FullName.Contains(typeof(TheConfigurationClass).Name));

        context.Scan(scanner);
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 19);
    }

    [Test]
    public void Can_Perform_Scan_With_No_Filtering()
    {
        context.ScanAllAssemblies();
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 45);
    }

    [Test]
    public void Can_Register_One_Configuration_Class()
    {
        context.Register<TheConfigurationClass>();
        context.Refresh();

        AssertExpectedObjectsAreRegisteredWith(context, 19);
        Assert.That(context.GetObject<SingletonParent>().Child, Is.Not.Null);
    }

    [Test]
    public void Can_Register_Several_Classes()
    {
        context.Register(typeof(TheImportedConfigurationClass), typeof(ServiceImpl));
        context.Refresh();

        Assert.That(context.GetObject<AnImportedType>(), Is.Not.Null);
        Assert.That(context.GetObject<ServiceImpl>(), Is.Not.Null);
    }

    [Test]
    public void Can_Register_With_Any_GenericApplicationContext()
    {
        using var genericContext = new GenericApplicationContext();
        genericContext.Register<TheImportedConfigurationClass>();
        genericContext.Refresh();

        Assert.That(genericContext.GetObject<AnImportedType>(), Is.Not.Null);
    }

    [TestCase(typeof(TheConfigurationClass))]
    [TestCase(typeof(ServiceImpl))]
    [TestCase(typeof(LazyImpl))]
    [TestCase(typeof(SingletonImpl))]
    [TestCase(typeof(ComponentScan.ComponentsAttributeLoad.PrototypeImpl))]
    [TestCase(typeof(ComponentScan.Qualifier.PrototypeImpl))]
    [TestCase(typeof(QualifierAttributeImpl))]
    public void Register_Gives_The_Definition_Of_A_Scan(Type type)
    {
        using var scanned = new CodeConfigApplicationContext();
        var assemblyScanner = new AssemblyObjectDefinitionScanner("Spring.Core.Tests");
        assemblyScanner.WithIncludeFilter(candidate => candidate == type);
        scanned.Scan(assemblyScanner);

        context.Register(type);

        Assert.That(context.GetObjectDefinitionNames(), Is.EquivalentTo(scanned.GetObjectDefinitionNames()));
        string name = scanned.GetObjectDefinitionNames().Single(x => !x.StartsWith("Spring.Context.Attributes.Internal"));
        var expected = (ScannedGenericObjectDefinition) scanned.GetObjectDefinition(name);
        var actual = (ScannedGenericObjectDefinition) context.GetObjectDefinition(name);
        Assert.That(actual.ObjectType, Is.EqualTo(type));
        Assert.That(actual.Scope, Is.EqualTo(expected.Scope));
        Assert.That(actual.IsLazyInit, Is.EqualTo(expected.IsLazyInit));
        Assert.That(DescribeQualifiers(actual), Is.EqualTo(DescribeQualifiers(expected)));
    }

    [Test]
    public void Register_Reads_The_Attributes_Of_The_Class()
    {
        context.Register(typeof(LazyImpl), typeof(ComponentScan.ComponentsAttributeLoad.PrototypeImpl), typeof(QualifierAttributeImpl));

        Assert.That(context.GetObjectDefinition("LazyInit").IsLazyInit, Is.True);
        Assert.That(context.GetObjectDefinition("Prototype").Scope, Is.EqualTo("prototype"));
        var qualified = (ScannedGenericObjectDefinition) context.GetObjectDefinition("Attribute");
        Assert.That(qualified.GetQualifier(nameof(MyQualifier)).GetMetadataAttribute("Foo").Value, Is.EqualTo("Funny"));
    }

    [Test]
    public void Registering_A_Class_Twice_Gives_One_Object()
    {
        context.Register<ServiceImpl>();
        context.Register<ServiceImpl>();
        context.Refresh();

        Assert.That(context.GetObjectsOfType(typeof(ServiceImpl)).Count, Is.EqualTo(1));
    }

    [Test]
    public void Can_Register_A_Class_Of_An_Assembly_Without_A_File()
    {
        // As in a program that is published as a single file, the assembly has no location.
        Assembly assembly = Assembly.Load(File.ReadAllBytes(typeof(StubFooDao).Assembly.Location));
        Type type = assembly.GetType(typeof(StubFooDao).FullName, throwOnError: true);
        Assert.That(assembly.Location, Is.Empty);

        context.Register(type);
        context.Refresh();

        Assert.That(context.GetObject(type.FullName), Is.InstanceOf(type));
    }

    [TestCase(typeof(MarkerTypeForScannerToFind), TestName = "Register_Refuses_A_Class_Without_An_Attribute")]
    [TestCase(typeof(AbstractComponent), TestName = "Register_Refuses_An_Abstract_Class")]
    [TestCase(typeof(IComponent), TestName = "Register_Refuses_An_Interface")]
    [TestCase(typeof(ClassWithTwoComponentAttributes), TestName = "Register_Refuses_A_Class_With_Two_Component_Attributes")]
    public void Register_Refuses_What_A_Scan_Leaves_Out(Type type)
    {
        Assert.That(
            () => context.Register(typeof(ServiceImpl), type),
            Throws.ArgumentException.With.Message.Contains(type.FullName).And.Property("ParamName").EqualTo("types"));
        Assert.That(context.GetObjectDefinitionNames(), Is.Empty);
    }

    [Test]
    public void Register_Refuses_An_Empty_List()
    {
        Assert.That(() => context.Register(), Throws.ArgumentException);
        Assert.That(() => context.Register(null), Throws.ArgumentException);
        Assert.That(() => context.Register(typeof(ServiceImpl), null), Throws.ArgumentException);
        Assert.That(context.GetObjectDefinitionNames(), Is.Empty);
    }

    private static IEnumerable<string> DescribeQualifiers(AbstractObjectDefinition definition)
    {
        foreach (AutowireCandidateQualifier qualifier in definition.GetQualifiers())
        {
            yield return qualifier.TypeName;
            foreach (string attribute in qualifier.AttributeNames)
            {
                yield return $"{qualifier.TypeName}.{attribute}={qualifier.GetAttribute(attribute)}";
            }
        }
    }

    private void AssertExpectedObjectsAreRegisteredWith(GenericApplicationContext context, int expectedDefinitionCount)
    {
        // only check names that are not part of configuration namespace test
        List<string> names = new List<string>(context.DefaultListableObjectFactory.GetObjectDefinitionNames());
        names.RemoveAll(x => x.StartsWith("ConfigurationNameSpace"));

        if (names.Count != expectedDefinitionCount)
        {
            Console.WriteLine("Actual types registered with the container:");
            foreach (var name in names)
            {
                Console.WriteLine(name);
            }
        }

        Assert.That(names.Count, Is.EqualTo(expectedDefinitionCount));
    }
}

[Component]
public abstract class AbstractComponent
{
}

[Component]
public interface IComponent
{
}

[Component]
[Service]
public class ClassWithTwoComponentAttributes
{
}

//DO NOT DELETE: this empty class req'd by the scanning tests!
public class MarkerTypeForScannerToFind
{
}
