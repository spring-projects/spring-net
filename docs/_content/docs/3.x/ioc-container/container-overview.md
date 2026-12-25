---
title: "Container overview"
description: "Configure, create and use a container, and define and name objects in it."
---

<div id="objects-basics"></div>

The interface `IApplicationContext` represents the Spring IoC container and is responsible for instantiating, configuring, and assembling many of the objects in your application. The container gets its instructions on what objects to instantiate, configure, and assemble by reading configuration meta data. The configuration meta data is represented in XML. The configuration meta data allows you to express the objects that compose your application and the rich interdependencies between such objects.

:::note

Note that other ways to specify the meta data, such as attributes and .NET code, are planned for future releases, the core IoC container does not assume any specific meta data format. The Java version of Spring already supports such functionality.

:::

Several implementations of the `IApplicationContext` interface are supplied out-of-the-box with Spring. In standalone applications it is common to create an instance of an `XmlApplicationContext` either programmatically or declaratively in your applications App.config file. In web applications Spring provides a `WebApplicationContext` implementation which is configured by adding a custom HTTP module and HTTP handler to your Web.config file. See the section on [Web Configuration](../web-framework/context-loading.md#web-configuration) for more details.

The following diagram is a high-level view of how Spring works. Your application classes are combined with configuration meta data so that after the ApplicationContext is created and initialized, you have a fully configured and executable system or application.

![The Spring.NET container combines your application classes and the configuration metadata into a configured system that is ready for use](../assets/container-in-action.gif)

## Configuration meta data {#objects-configuration-metadata}

As the preceding diagram shows, the Spring IoC container consumes a form of *configuration meta data*; this configuration meta data represents how you as an application developer tell the Spring container to instantiate, configure, and assemble the objects in your application. Configuration meta data is supplied in a simple and intuitive XML format

:::note

XML-based meta data is by far the most commonly used form of configuration meta data. It is not however the only form of configuration meta data that is allowed. The Spring IoC container itself is totally decoupled from the format in which this configuration meta data is actually written. Attribute based and code based meta data will be part of an upcoming release and it is already part of the Spring Java framework.

:::

Spring configuration consists of at least one and typically more than one object definition that the container must manage. XML- based configuration shows these objects as `<object/>` elements inside a top-level \<objects/> element.

These object definitions correspond to the actual objects that make up your application. Typically you define service layer objects, data access objects (DAOs), presentation objects such as ASP.NET page instances, infrastructure objects such as NHibernate `SessionFactories`, and so forth. Typically one does not configure fine-grained domain objects in the container, because it is usually the responsibility of DAOs and business logic to create/load domain objects.

The following example shows the basic structure of XML-based configuration meta data:

```xml
<objects xmlns="http://www.springframework.net">

  <object id="..." type="...">
    <!-- collaborators and configuration for this object go here -->
  </object>

  <object id="...." type="...">
    <!-- collaborators and configuration for this object go here -->
  </object>

  <!-- more object definitions go here -->

</objects>
```

The `id` attribute is a string that you use to identify the individual object definition. The type attribute defines the type of the object and uses the fully qualified type name, including the assembly name. The value of the `id` attribute refers to collaborating objects. The XML for referring to collaborating objects is not shown in this example; [Dependencies](dependencies.md) for more information.

Spring.NET comes with an XSD schema to make the validation of the XML object definitions a whole lot easier. The XSD document is thoroughly documented so feel free to take a peek inside (see [Spring.NET's `spring-objects.xsd`](../spring-objects-xsd.md)). The XSD is currently used in the implementation code to validate the XML document. The XSD schema serves a dual purpose in that it also facilitates the editing of XML object definitions inside an XSD aware editor (typically Visual Studio) by providing validation (and Intellisense support in the case of Visual Studio). You may wish to refer to [Visual Studio.NET Integration](../visual-studio.md) for more information regarding such integration.

## Instantiating a container {#objects-factory-instantiation}

Instantiating a Spring IoC container is straightforward. The location path or paths suppied to an IApplicationContext constructor are actually resource strings that allow the container to load configuration meta data from a variety of external resources such as the local file system, embedded assembly resources, and so on.

```csharp
IApplicationContext context = new XmlApplicationContext("services.xml", "data-access.xml");
```

The following example shows the service layer objects `(services.xml)` configuration file.

```xml
<objects xmlns="http://www.springframework.net">

  <object id="PetStore" type="PetStore.Services.PetStoreService, PetStore">
    <property name="AccountDao" ref="AccountDao"/>
    <property name="ItemDao" ref="ItemDao"/>
    <!-- additional collaborators and configuration for this object go here -->
  </object>

  <!-- more object definitions for services go here -->

</objects>
```

The following example shows the data access objects `(daos.xml)` configuration file:

```xml
<objects xmlns="http://www.springframework.net">

  <object id="AccountDao" type="Petstore.Dao.HibernateAccountDao, PetStore">
    <!-- additional collaborators and configuration for this object go here -->
  </object>

  <object id="ItemDao" type="Petstore.Dao.HibernateItemDao, PetStore">
    <!-- additional collaborators and configuration for this object go here -->
  </object>

  <!-- more object definitions for data access objects go here -->
</objects>
```

In the preceeding example, the service layer consists of the class `PetStoreService`, and two data access objects of the type `HibernateAccountDao` and `HibernateItemDao` are based on the NHibernate Object/Relational mapping framework. The property name element refers to the name of the class's property, and the ref element refers to the name of another object definition. This linkage between id and ref elements expresses the dependency between collaborating objects. For details of configuring an object's dependencies, see [Dependencies](dependencies.md).

### Loading configuration meta data from non-default resource locations

In the previous example the configuration resources are assumed to be located in the bin\Debug directory. You can use Spring's [`IResource`](http://www.springframework.net/doc-latest/api/net-2.0/html/Spring.Core~Spring.Core.IO.IResource.html) abstraction to load resources from other locations.

The following example shows how to create an IoC container referring to resources located in the root directory of the filesystem an as an embedded assembly resource.

```csharp
IApplicationContext context = new XmlApplicationContext(
                 "file:///services.xml",
                 "assembly://MyAssembly/MyDataAccess/data-access.xml");
```

The above example uses Spring.NET's [`IResource`](http://www.springframework.net/doc-latest/api/net-2.0/html/Spring.Core~Spring.Core.IO.IResource.html) abstraction. The `IResource` interface provides a simple and uniform interface to a wide array of IO resources that can represent themselves as `System.IO.Stream`.

:::note

After you learn about Spring's IoC container, you may want to know more about Spring's [`IResource`](http://www.springframework.net/doc-latest/api/net-2.0/html/Spring.Core~Spring.Core.IO.IResource.html) abstraction to load meta data from other locations as desribed below and alsoin the chapter [Resources](../resources.md)

:::

These resources are most frequently files or URLs but can also be resources that have been embedded inside a .NET assembly. A simple URI syntax is used to describe the location of the resource, which follows the standard conventions for files, i.e. `file:///services.xml` and other well known protocols such as http.

The following snippet shows the use of the URI syntax for referring to a resource that has been embedded inside a .NET assembly, `assembly://<AssemblyName>/<NameSpace>/<ResourceName>`. The `IResource` abstraction is explained further in [Introduction](../resources.md#objects-iresource).

:::note

To create an embedded resource using Visual Studio you must set the Build Action of the .xml configuration file to Embedded Resource in the file property editor. Also, you will need to explicitly rebuild the project containing the configuration file if it is the only change you make between successive builds. If using NAnt to build, add a \<resources> section to the csc task. For example usage, look at the Spring.Core.Tests.build file included the distribution.

:::

### Declarative configuration of the container in App.config/Web.config

You can also create a container by using a custom configuration section in the standard .NET application configuration file (one of `App.config` or `Web.config`). A custom configuration section that creates the same `IApplicationContext` as the previous example is

```xml
<spring>
  <context>
    <resource uri="file://services.xml"/>
    <resource uri="assembly://MyAssembly/MyDataAccess/data-access.xml"/>
  </context>
</spring>
```

The context type (specified as the value of the `type` attribute of the `context` element) is optional. In a standalone application the context type defaults to the `Spring.Context.Support.XmlApplicationContext` class and in a Web application defaults to WebApplicationContext. An example of explicitly configuring the context type The following example shows explicit use of the context type attribute:

```xml
<spring>
  <context type="Spring.Context.Support.XmlApplicationContext, Spring.Core">
    <resource uri="file:///services.xml"/>
    <resource uri="assembly://MyAssembly/MyDataAccess/data-access.xml"/>
  </context>
</spring>
```

To acquire a reference to an `IApplicationContext` using a custom configuration section, one simply uses the following code;

```csharp
IApplicationContext ctx = ContextRegistry.GetContext();
```

The `ContextRegistry` is used to both instantiate the application context and to perform service locator style access to other objects. (See [Service Locator access](service-locator.md) for more information). The glue that makes this possible is an implementation of the Base Class Library (BCL) provided `IConfigurationSectionHandler` interface, namely the `Spring.Context.Support.ContextHandler` class. The handler class needs to be registered in the `configSections` section of the .NET configuration file as shown below.

```xml
<configSections>
  <sectionGroup name="spring">
    <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
  </sectionGroup>
</configSections>
```

This declaration now enables the use of a custom context section starting at the `spring` root element.

In some usage scenarios, user code will not have to explicitly instantiate an appropriate implementation `IApplicationContext` interface, since Spring.NET code will do it for you. For example, the ASP.NET web layer provides support code to load a Spring.NET `WebApplicationContext` automatically as part of the normal startup process of an ASP.NET web application. As such, once the container has been created for you, it is often the case that you will never need to explicitly interact with it again in your code, for example when configuring ASP.NET pages.

Spring.NET comes with an XSD schema to make the validation of the XML object definitions a whole lot easier. The XSD document is thoroughly documented so feel free to take a peek inside (see [Spring.NET's `spring-objects.xsd`](../spring-objects-xsd.md)). The XSD is currently used in the implementation code to validate the XML document. The XSD schema serves a dual purpose in that it also facilitates the editing of XML object definitions inside an XSD aware editor (typically Visual Studio) by providing validation (and Intellisense support in the case of Visual Studio). You may wish to refer to [Visual Studio.NET Integration](../visual-studio.md) for more information regarding such integration.

Your XML object definitions can also be defined within the standard .NET application configuration file by registering the `Spring.Context.Support.DefaultSectionHandler` class as the configuration section handler for inline object definitions. This allows you to completely configure one or more `IApplicationContext` instances within a single standard .NET application configuration file as shown in the following example.

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
      <section name="objects" type="Spring.Context.Support.DefaultSectionHandler, Spring.Core" />
    </sectionGroup>
  </configSections>

  <spring>

    <context>
      <resource uri="config://spring/objects"/>
    </context>

    <objects xmlns="http://www.springframework.net">
        ...
    </objects>

  </spring>

</configuration>
```

Other options available to structure the configuration files are described in [Context Hierarchies](application-context-features.md#context-functionality-hierarchy) and [Composing XML-based configuration meta data](#objects-factory-xml-import).

The `IApplicationContext` can be configured to register other resource handlers, custom parsers to integrate user-contributed XML schema into the object definitions section, type converters, and define type aliases. These features are discussed in section [Configuration of IApplicationContext](application-context-configuration.md)

### Composing XML-based configuration meta data {#objects-factory-xml-import}

It can be useful to have object definitions span multiple XML files. Often each individual XML configuration file represents a logical layer or module in your architecture.

You can use the `IApplicationContext` constructor to load object definitions from all these XML fragments. This constructor takes multiple `IResource` locations, as was shown in the previous section. Alternatively, use one or more occurrences of the `<import/>` element to load object definitions from another file (or files). For example:

```xml
<objects xmlns="http://www.springframework.net">

  <import resource="services.xml"/>
  <import resource="resources/messageSource.xml"/>
  <import resource="/resources/themeSource.xml"/>

  <object id="object1" type="..."/>
  <object id="object2" type="..."/>

</objects>
```

In the preceeding example, external object definitions are being loaded from three files, `services.xml`, `messageSource.xml`, and `themeSource.xml`. All location paths are relative to the definition file doing the importing, so `services.xml` must be in the same directory as the file doing the importing, while `messageSource.xml` and `themeSource.xml` must be in a `resources` location below the location of the importing file. As you can see, a leading slash is ignored, but given that these paths are relative, it is better form not to use the slash at all. The contents of the files being imported, including the top level `<objects/>` element, must be valid XML object definitions according to the Spring Schema.

## Using the container {#objects-factory-client}

An `IApplicationContext` is the interface for an advanced factory capable of maintaining a registry of different objects and their dependencies. Using the method `GetObject(string)` or the indexer `[string]` you can retrieve instances of your objects.

The `IApplicationContext` enables you to read object definitions and access them as follows:

```csharp
// create and configure objects
IApplicationContext context = new XmlApplicationContext("services.xml", "daos.xml");

// retrieve configured instance
PetStoreService service = (PetStoreService) context.GetObject("PetStoreService");

// use configured instance
IList userList = service.GetUserNames();
```

You use the method `GetObject` to retrieve instances of your objects. The IApplicationContext interface has a few other methods for retrieving objects, but ideally your application code should never use them. Indeed, your application code should have no calls to the GetObject method at all, and thus no dependency on Spring APIs at all. For example, Spring's integration with web frameworks provides for dependency injection for various web framework classes such as ASP.NET pages and user controls.

:::note

The syntactical inconvenience of the cast will be addressed in a future release of Spring.NET that is based on a generic API. Note, that even when using a generic API, looking up an object by name in no way guarantees that the return type will be that of the generic type.

:::

## Object definition overview {#objects-definition}

A Spring IoC container manages one or more objects. These objects are created with the configuration meta data that you supply to the container.

Within the container itself, these object definitions are represented as `IObjectDefinition` objects, which contain (among other information) the following meta data:

- *A type name*: typically the actual implementation class of the object being defined..
- Object behavioral configuration elements, which state how the object should behave in the container (i.e. prototype or singleton, lifecycle callbacks, and so forth)
- References to other objects which are needed for the object to do its work: these references are also called *collaborators* or *dependencies*.
- Other configuration settings to set in the newly created object. An example would be the number of threads to use in an object that manages a worker thread pool, or the size limit of the pool.

This meta data translates to a set of properties that make up each object definition. The following table lists some of these properties, with links to documentation

**Object definition explanation**

| Property | More info |
| --- | --- |
| type | [Instantiating objects](#objects-factory-class) |
| id and name | [Naming objects](#objects-objectname) |
| singleton or prototype | [Object Scopes](object-scopes.md) |
| object properties | [Dependency injection](dependencies.md#objects-factory-collaborators) |
| constructor arguments | [Dependency injection](dependencies.md#objects-factory-collaborators) |
| autowiring mode | [Autowiring collaborators](dependencies.md#objects-factory-autowire) |
| dependency checking mode | [Checking for dependencies](dependencies.md#objects-factory-dependencies) |
| initialization method | [Lifecycle interfaces](object-lifecycle.md#objects-factory-lifecycle) |
| destruction method | [Lifecycle interfaces](object-lifecycle.md#objects-factory-lifecycle) |

In addition to object definitions which contain information on how to create a specific object, the `IApplicationContext` implementations also permit the registration of existing objects that are created outside the container, by users. This is done by accessing the `ApplicationContext's` `IObjectFactory` via the property `ObjectFactory` which returns the `IObjectFactory` implementation `DefaultListableObjectFactory`. `DefaultListableObjectFactory` supports registration through the methods `RegisterSingleton(..)` and `RegisterObjectDefinition(..)`. However, typical applications work soley with objects defined through meta data object definitions.

### Naming objects {#objects-objectname}

Every object has one or more identifiers. These identifiers must be unique within the container that hosts the objects. An object usually has only one identifier, but if it requires more than one, the extra ones can be considered aliases.

:::note

A convention that has evolved is to use the standard C# convention for Property names when naming objects. That is, object names start with a uppercase letter, and are camel-cased from then on. Examples of such names would be (without quotes) 'AccountManager', 'AccountService', 'UserDao', 'LoginController', and so forth.

Naming object consistently makes your configuration easier to read and understand, and if you are using Spring AOP it helps a lot when applying advice to a set of objects related by name.

:::

When using XML-based configuration meta data, you use the `'id'` and/or `'name'`attributes to specify the object identifier(s). The `'id'` attribute allows you to specify exactly one id, and because it is a real XML element ID attribute, the XML parser is able to do some extra validation when other elements reference the id. As such, it is the preferred way to specify an object id. However, the XML specification does limit the characters which are legal in XML IDs. This is usually not a constraint, but if you have a need to use one of these special XML characters, or want to introduce other aliases to the object, you can specify them in the `'name'` attribute , separated by a comma (`,`), semicolon (`;`), or whitespace.

:::note

You are not required to supply a name or id for a object. If no name or id is supplied explicitly, the container will generate a unique name for that object. However, if you want to refer to that object by name, through the use of the ref element or Service Location style lookup, you must provide a name. The motivations for not supplying a name for a object are to use [autowiring](dependencies.md#objects-factory-autowire) and [inline-objects](dependencies.md#objects-inline-object) which will be discussed later.

:::

#### Aliasing an object outside the object definition

In an object definition itself, you may supply more than one name for the object, by using a combination of up to one name specified by the `id` attribute, and any number of other names in the `name` attribute. These names are equivalent aliases to the same object, and are useful for some situations, such as allowing each component in an application to refer to a common dependency by using a object name that is specific to that component itself.

Specifying all aliases where the object is actually defined is not always adequate, however. It is sometimes desirable to introduce an alias for an object that is defined elsewhere. This is commonly the case in large systems where configuration is split amongst each subsystem, each subsystem having its own set of object definitions. In XML-based configuration meta data, you can use of the \<alias/> element to accomplish this.

```xml
<alias name="fromName" alias="toName"/>
```

In this case, an object in the same container which is named `fromName`, may also after the use of this alias definition, be referred to as `toName`.

For example, the configuration meta data for subsystem A may refer to a DbProvider via the name 'SubsystemA-DbProvider. The configuration meta data for subsystem B may refer to a DbProvider via the name 'SubsystemB-DbProvider'. When composing the main application that uses both these subsystems the main application refers to the DbProvider via the name 'MyApp-DbProvider'. To have all three names refer to the same object you add to the MyApp configuration meta data the following aliases definitions:

```xml
<alias name="SubsystemA-DbProvider" alias="SubsystemB-DbProvider"/>
<alias name="SubsystemA-DbProvider" alias="MyApp-DbProvider"/>
```

Now each component and the main app can refer to the connection through a name that is unique and guaranteed not to clash with any other definition (effectively there is a namespace), yet they refer to the same object.

## Instantiating objects {#objects-factory-class}

An object definition essentially is a recipe for creating one or more objects. The container looks at the recipe for a named object when asked, and uses the configuration meta data encapsulated by that object definition to create (or acquire) an actual object.

If you are using XML-based configuration meta data, you can specify the type of object that is to be instantiated in the `'type'` attribute of the `<object/>` element. This `'type'` attribute (which internally is a `Type` property on a `IObjectDefinition` instance) is usually mandatory. (For exceptions see the section called [Instantiation using an instance factory method](#objects-factory-class-instance-factory-method) and [Object definition inheritance](object-definition-inheritance.md).) You use the Type property in one of two ways:

- Typically, to specify the type of of the object to be constructed in the case where the container itself directly creates the object by calling its constructor reflectively, somewhat equivalent to C# code using the *'new'* operator.
- To specify the actual class containing the `static` factory method that will be invoked to create the object, in the less common case where the container invokes a `static` *factory* method on a class to create the object. The object type returned from the invocation of the `static` factory method may be the same type or another type entirely.

### Instantiatoin with a constructor {#objects-factory-class-ctor}

When you create an object using the constructor approach, all normal classes are usable by and compatible with Spring. That is, the class being developed does not need to implement any specific interfaces or to be coded in a specific fashion. Simply specifying the object type should be sufficient. However, depending on what type of IoC you are going to use for that specific object, you may need to create a default constructor.

With XML-based configuration meta data you can specify your object class as follows:

```xml
<object id="exampleObject" type="Examples.ExampleObject, ExamplesLibrary"/>
```

For details about the mechanism for supplying arguments to the constructor (if required), and setting object instance properties after the object is constructed, see [Dependency injection](dependencies.md#objects-factory-collaborators).

This XML fragment describes an object definition that will be identified by the *exampleObject* name, instances of which will be of the `Examples.ExampleObject` type that has been compiled into the `ExamplesLibrary` assembly. Take special note of the structure of the `type` attribute's value... the namespace-qualified name of the class is specified, followed by a comma, followed by (at a bare minimum) the name of the assembly that contains the class. In the preceding example, the `ExampleObject` class is defined in the `Examples` namespace, and it has been compiled into the `ExamplesLibrary` assembly.

The name of the assembly that contains the type *must* be specified in the `type` attribute. Furthermore, it is recommended that you specify the fully qualified assembly name [^1] in order to guarantee that the type that Spring.NET uses to instantiate your object (s) is indeed the one that you expect. Usually this is only an issue if you are using classes from (strongly named) assemblies that have been installed into the Global Assembly Cache (GAC).

If you have defined nested classes use the addition symbol, +, to reference the nested class. For example, if the class `Examples.ExampleObject` had a nested class `Person` the XML declaration would be

```xml
<object id="exampleObject" type="Examples.ExampleObject+Person, ExamplesLibrary"/>
```

If you are defining classes that have been compiled into assemblies that are available to your application (such as the `bin` directory in the case of ASP.NET applications) via the standard assembly probing mechanisms, then you can specify simply the name of the assembly (e.g. `ExamplesLibrary.Data`)... this way, when (or if) the assemblies used by your application are updated, you won't have to change the value of every `<object/>` definition's `type` attribute to reflect the new version number (if the version number has changed)... Spring.NET will automatically locate and use the newer versions of your assemblies (and their attendant classes) from that point forward.

### Instantiation with a static factory method {#objects-factory-class-static-factory-method}

When defining an object which is to be created using a static factory method, you use the type attribute to specify the type containing the static factory method and an attribute named factory-method to specify the name of the factory method itself. You should be able to call this method (with an optional list of arguments as described later) and return a live object, which subsequently is treated as if it had been created through a constructor. One use for such an object definition is to call static factories in legacy code.

The following object definition specifies that the object will be created by calling a factory-method. The definition does not specify the type of the returned object, only the type containing the factory method. In this example, `CreateInstance` must be a static method.

```xml
<object id="exampleObject"
      type="Examples.ExampleObjectFactory, ExamplesLibrary"
      factory-method="CreateInstance"/>
```

For details about the mechanism for supplying (optional) arguments to the factory method and setting object instance properties after it has been returned from the factory, see [Dependencies and configuration in detail](dependencies.md#object-factory-properties-detailed)

### Object creation via an instance factory method {#objects-factory-class-instance-factory-method}

Similar to instantiation through a [static factory method](#objects-factory-class-static-factory-method), instantiation with an instance factory method invokes a a non-static method on an existing object from the container to create a new object. To use this mechanism, leave the `type` attribute empty, and in the `factory-object` attribute specify the name of an object in the current (or parent/ancestor) container that contains the instance method that is to be invoked to create the object. Set the name of the factory method itself with the `factory-method` attribute.

```xml
<!-- the factory object, which contains an instance method called 'CreateInstance' -->
<object id="exampleFactory" type="...">
  <!-- inject any dependencies required by this object -->
</object>

<!-- the object that is to be created by the factory object -->
<object id="exampleObject"
      factory-method="CreateInstance"
      factory-object="exampleFactory"/>
```

This approach shows that the factory object itself can be managed and configured through dependency injection (DI). See [Dependencies and configuraiton in detail](dependencies.md#object-factory-properties-detailed).

:::note

In Spring documentation, '*factory object*', refers to an object that is configured in the Spring container that will create objects via an [instance](#objects-factory-class-instance-factory-method) or [static](#objects-factory-class-static-factory-method) factory method. By contrast, `IFactoryObject` (notice the capitalization) refers to a Spring-specific `IFactoryObject` .

:::

## Object creation of generic types {#objects-creation-generic-types}

Generic types can also be created in much the same manner an non-generic types.

### Object creation of generic types via constructor invocation {#objects-factory-generic-class-ctor}

The following examples shows the definition of simple generic types and how they can be created in Spring's XML based configuration file.

```csharp
namespace GenericsPlay
{
    public class FilterableList<T>
    {
        private List<T> list;

        private String name;

        public List<T> Contents
        {
            get { return list; }
            set { list = value; }
        }

        public String Name
        {
            get { return name; }
            set { name = value; }
        }

        public List<T> ApplyFilter(string filterExpression)
        {
            /// should really apply filter to list ;)
            return new List<T>();
        }

    }
}
```

The XML configuration to create and configure this object is shown below

```xml
<object id="myFilteredIntList" type="GenericsPlay.FilterableList&lt;int>, GenericsPlay">
  <property name="Name" value="My Integer List"/>
</object>
```

There are a few items to note in terms how to specify a generic type. First, the left bracket that specifies the generic type, i.e. `<`, is replaced with the string &amp;lt; due to XML escape syntax for the less than symbol. Yes, we all realize this is less than ideal from the readability point of view. Second, the generic type arguments can not be fully assembly qualified as the comma is used to separate generic type arguments. Alternative characters used to overcome the two quirks can be implemented in the future but so far, all proposals don't seem to help clarify the text. The suggested solution to improve readability is to use type aliases as shown below

```xml
<typeAliases>
 <alias name="GenericDictionary" type=" System.Collections.Generic.Dictionary&lt;,>" />
 <alias name="myDictionary" type="System.Collections.Generic.Dictionary&lt;int,string>" />
</typeAliases>
```

So that instead of something like this

```xml
<object id="myGenericObject"
        type="GenericsPlay.ExampleGenericObject&lt;System.Collections.Generic.Dictionary&lt;int , string>>, GenericsPlay" />
```

It can be shortened to

```xml
<object id="myOtherGenericObject"
        type="GenericsPlay.ExampleGenericObject&lt;GenericDictionary&lt;int , string>>, GenericsPlay" />
```

or even shorter

```xml
<object id="myOtherOtherGenericObject"
        type="GenericsPlay.ExampleGenericObject&lt;MyIntStringDictionary>, GenericsPlay" />
```

Refer to [Configuration of IApplicationContext](application-context-configuration.md) for additional information on using type aliases.

### Object creation of generic types via static factory method {#objects-factory-generic-static-factory}

The following classes are used to demonstrate the ability to create instances of generic types that themselves are created via a static generic factory method.

```csharp
public class TestGenericObject<T, U>
{
    public TestGenericObject()
    {
    }

    private IList<T> someGenericList = new List<T>();

    private IDictionary<string, U> someStringKeyedDictionary =
        new Dictionary<string, U>();

    public IList<T> SomeGenericList
    {
        get { return someGenericList; }
        set { someGenericList = value; }
    }

    public IDictionary<string, U> SomeStringKeyedDictionary
    {
        get { return someStringKeyedDictionary; }
        set { someStringKeyedDictionary = value; }
    }

}
```

The accompanying factory class is

```csharp
public class TestGenericObjectFactory
{
    public static TestGenericObject<V, W> StaticCreateInstance<V, W>()
    {
        return new TestGenericObject<V, W>();
    }

    public TestGenericObject<V, W> CreateInstance<V, W>()
    {
        return new TestGenericObject<V, W>();
    }
}
```

The XML snippet to create an instance of TestGenericObject where `V` is a List of integers and `W` is an integer is shown below

```xml
<object id="myTestGenericObject"
        type="GenericsPlay.TestGenericObjectFactory, GenericsPlay"
        factory-method="StaticCreateInstance&lt;System.Collections.Generic.List&lt;int>,int>"
/>
```

The StaticCreateInstance method is responsible for instantiating the object that will be associated with the id 'myTestGenericObject'.

### Object creation of generic types via instance factory method {#objects-factory-generic-instance-factory}

Using the class from the previous example the XML snippet to create an instance of a generic type via an instance factory method is shown below

```xml
<object id="exampleFactory" type="GenericsPlay.TestGenericObject&lt;int,string>, GenericsPlay"/>

<object id="anotherTestGenericObject"
        factory-object="exampleFactory"
        factory-method="CreateInstance&lt;System.Collections.Generic.List&lt;int>,int>"/>
```

This creates an instance of `TestGenericObject<List<int>,int>`

[^1]: More information about assembly names can be found in the *Assembly Names* section of the .NET Framework Developer's Guide (installed as part of the .NET SDK), or online at Microsoft's MSDN website, by searching for *Assembly Names*.
