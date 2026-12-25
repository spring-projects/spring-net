---
title: "Container extension points"
description: "Extend the container with object post-processors, factory post-processors and factory objects."
---

The IoC component of the Spring Framework has been designed for extension. There is typically no need for an application developer to subclass any of the various `IObjectFactory` or `IApplicationContext` implementation classes. The Spring IoC container can be infinitely extended by plugging in implementations of special integration interfaces. The next few sections are devoted to detailing all of these various integration interfaces.

## Customizing objects with `IObjectPostProcessors` {#objects-factory-customizing}

The first extension point that we will look at is the `Spring.Objects.Factory.Config.IObjectPostProcessor` interface. This interface defines a number of callback methods that you as an application developer can implement in order to provide your own (or override the containers default) instantiation logic, dependency-resolution logic, and so forth. If you want to do some custom logic after the Spring container has finished instantiating, configuring and otherwise initializing an object, you can plug in one or more `IObjectPostProcessor` implementations.

You can configure multiple `IObjectPostProcessors` if you wish. You can control the order in which these `IObjectPostProcessor` execute by setting the 'Order' property (you can only set this property if the `IObjectPostProcessor` implements the `IOrdered` interface; if you write your own `IObjectPostProcessor` you should consider implementing the `IOrdered` interface too); consult the SDK docs for the `IObjectPostProcessor` and `IOrdered` interfaces for more details.

:::note

`IObjectPostProcessor` operate on object instances; that is to say, the Spring IoC container will have instantiated a object instance for you, and then `IObjectPostProcessors` get a chance to do their stuff. If you want to change the actual object definition (that is the recipe that defines the object), then you rather need to use a `IObjectFactoryPostProcessor` (described below in the section entitled [Customizing configuration meta data with IObjectFactoryPostProcessors.](#objects-factory-customizing-factory-postprocessors)

Also, `IObjectPostProcessors` are scoped per-container. This is only relevant if you are using container hierarchies. If you define a `IObjectPostProcessor` in one container, it will only do its stuff on the objects in that container. Objects that are defined in another container will not be post-processed by `IObjectPostProcessors` in another container, even if both containers are part of the same hierarchy.

:::

The `Spring.Objects.Factory.Config.IObjectPostProcessor` interface, which consists of two callback methods shown below.

```csharp
object PostProcessBeforeInitialization(object instance, string name);

object PostProcessAfterInitialization(object instance, string name);
```

When such a class is registered as a post-processor with the container, for each object instance that is created by the container,(see below for how this registration is effected), for each object instance that is created by the container, the post-processor will get a callback from the container both *before* any initialization methods (such as the `AfterPropertiesSet` method of the `IInitializingObject` interface and any declared init method) are called, and also afterwards. The post-processor is free to do what it wishes with the object, including ignoring the callback completely. An object post-processor will typically check for marker interfaces, or do something such as wrap an object with a proxy. Some Spring.NET AOP infrastructure classes are implemented as object post-processors as they do this proxy-wrapping logic.

Other extensions to the `IObjectPostProcessors` interface are `IInstantiationAwareObjectPostProcessor` and `IDestructionAwareObjectPostProcessor` defined below

```csharp
public interface IInstantiationAwareObjectPostProcessor : IObjectPostProcessor
{
     object PostProcessBeforeInstantiation(Type objectType, string objectName);

     bool PostProcessAfterInstantiation(object objectInstance, string objectName);

     IPropertyValues PostProcessPropertyValues(IPropertyValues pvs, PropertyInfo[] pis, object objectInstance, string objectName);
}

public interface IDestructionAwareObjectPostProcessor : IObjectPostProcessor
{
     void PostProcessBeforeDestruction (object instance, string name);
}
```

The `PostProcessBeforeInstantiation` callback method is called right before the container creates the object. If the object returned by this method is not null then the default instantiation behavior of the container is short circuited. The returned object is the one registered with the container and no other `IObjectPostProcessor` callbacks will be invoked on it. This mechanism is useful if you would like to expose a proxy to the object instead of the actual target object. The `PostProcessAfterInstantiation` callback method is called after the object has been instantiated but before Spring performs property population based on explicit properties or autowiring. A return value of false would short circuit the standard Spring based property population. The callback method `PostProcessPropertyValues` is called after Spring collects all the property values to apply to the object, but before they are applied. This gives you the opportunity to perform additional processing such as making sure that a property is set to a value if it contains a `[Required]` attribute or to perform attribute based wiring, i.e. adding the attribute `[Inject("objectName")]` on a property. Both of these features are scheduled to be included in Spring .12.

The `IDestructionAwareObjectPostProcessor` callback contains a single method, `PostProcessBeforeDestruction`, which is called before a singleton's destroy method is invoked.

It is important to know that the `IObjectFactory` treats object post-processors slightly differently than the `IApplicationContext`. An `IApplicationContext` will automatically detect any objects which are deployed into it that implement the `IObjectPostProcessor` interface, and register them as post-processors, to be then called appropriately by the factory on object creation. Nothing else needs to be done other than deploying the post-processor in a similar fashion to any other object. On the other hand, when using plain `IObjectFactories`, object post-processors have to manually be explicitly registered, with a code sequence such as...

```csharp
ConfigurableObjectFactory factory = new .....; // create an IObjectFactory
... // now register some objects
// now register any needed IObjectPostProcessors
MyObjectPostProcessor pp = new MyObjectPostProcessor();
factory.AddObjectPostProcessor(pp);
// now start using the factory
...
```

This explicit registration step is not convenient, and this is one of the reasons why the various `IApplicationContext` implementations are preferred above plain `IObjectFactory` implementations in the vast majority of Spring-backed applications, especially when using IObjectPostProcessors.

:::note

IObjectPostProcessors and AOP auto-proxying

Classes that implement the `IObjectPostProcessor` interface are special, and so they are treated differently by the container. All `IObjectPostProcessors` and their directly referenced object will be instantiated on startup, as part of the special startup phase of the IApplicationContext, then all those `IObjectPostProcessors` will be registered in a sorted fashion - and applied to all further objects. Since AOP auto-proxying is implemented as a `IObjectPostProcessor` itself, no `IObjectPostProcessors` or directly referenced objects are eligible for auto-proxying (and thus will not have aspects 'woven' into them). For any such object, you should see an info log message: “Object 'foo' is not eligible for getting processed by all `IObjectPostProcessors` (for example: not eligible for auto-proxying)”.

:::

### Example: Hello World, IObjectPostProcessor-style {#object-factory-extension-opp-examples-hw}

This first example is hardly compelling, but serves to illustrate basic usage. All we are going to do is code a custom IObjectPostProcessor implementation that simply invokes the ToString() method of each object as it is created by the container and prints the resulting string to the system console. Yes, it is not hugely useful, but serves to get the basic concepts across before we move into the second example which is actually useful. The basis of the example is the MovieFinder quickstart that is included with the Spring.NET distribution.

Find below the custom IObjectPostProcessor implementation class definition

```csharp
using System;
using Spring.Objects.Factory.Config;

namespace Spring.IocQuickStart.MovieFinder
{
    public class TracingObjectPostProcessor : IObjectPostProcessor
    {
        public object PostProcessBeforeInitialization(object instance, string name)
        {
            return instance;
        }

        public object PostProcessAfterInitialization(object instance, string name)
        {
            Console.WriteLine("Object '" + name + "' created : " + instance.ToString());
            return instance;
        }
    }
}
```

And the following configuration

```xml
<?xml version="1.0" encoding="utf-8" ?>
<objects xmlns="http://www.springframework.net" >
  <description>An example that demonstrates simple IoC features.</description>

  <object id="MyMovieLister"
          type="Spring.IocQuickStart.MovieFinder.MovieLister, Spring.IocQuickStart.MovieFinder">
    <property name="movieFinder" ref="MyMovieFinder"/>
  </object>

  <object id="MyMovieFinder"
          type="Spring.IocQuickStart.MovieFinder.SimpleMovieFinder, Spring.IocQuickStart.MovieFinder"/>

  <!-- when the above objects are instantiated, this custom IObjectPostProcessor implementation
       will output the fact to the system console -->
  <object type="Spring.IocQuickStart.MovieFinder.TracingObjectPostProcessor, Spring.IocQuickStart.MovieFinder"/>
</objects>
```

Notice how the TracingObjectPostProcessor is simply defined; it doesn't even have a name, and because it is a object it can be dependency injected just like any other object.

Find below a small driver script to exercise the above code and configuration;

```csharp
IApplicationContext ctx =
        new XmlApplicationContext(
            "assembly://Spring.IocQuickStart.MovieFinder/Spring.IocQuickStart.MovieFinder/AppContext.xml");

MovieLister lister = (MovieLister) ctx.GetObject("MyMovieLister");
Movie[] movies = lister.MoviesDirectedBy("Roberto Benigni");
LOG.Debug("Searching for movie...");
foreach (Movie movie in movies)
{
  LOG.Debug(string.Format("Movie Title = '{0}', Director = '{1}'.", movie.Title, movie.Director));
}
LOG.Debug("MovieApp Done.");
```

The output of executing the above program will be:

```text
INFO  - Object 'Spring.IocQuickStart.MovieFinder.TracingObjectPostProcessor' is not eligible for being processed by all IObjectPostProcessors
       (for example: not eligible for auto-proxying).
Object 'MyMovieFinder' created : Spring.IocQuickStart.MovieFinder.SimpleMovieFinder
Object 'MyMovieLister' created : Spring.IocQuickStart.MovieFinder.MovieLister
DEBUG - Searching for movie...
DEBUG - Movie Title = 'La vita e bella', Director = 'Roberto Benigni'.
DEBUG - MovieApp Done.
```

### Example: the RequiredAttributeObjectPostProcessor {#object-factory-extension-opp-examplesrapp}

Using callback interfaces or attributes in conjunction with a custom IObjectPostProcessor implementation is a common means of extending the Spring IoC container. The `[Required]` attribute in the `Spring.Objects.Factory.Attributes` namespace can be used to *mark* a property as being *'required-to-be-set'* (i.e. an setter property with this attribute applied must be configured to be dependency injected with a value), else an `ObjectInitializationException` will be thrown by the container at runtime.

The best way to illustrate the usage of this attribute is with an example.

```csharp
public class MovieLister
{
  // the MovieLister has a dependency on the MovieFinder
  private IMovieFinder _movieFinder;

  // a setter property so that the Spring container can 'inject' a MovieFinder
  [Required]
  public IMovieFinder MovieFinder
  {
    set { _movieFinder = value; }
  }

  // business logic that actually 'uses' the injected MovieFinder is omitted...

}
```

Hopefully the above class definition reads easy on the eye. Any and all `IObjectDefinitions` for the `MovieLister` class must be provided with a value.

Let's look at an example of some XML configuraiton that will not pass validation.

```xml
<object id="MyMovieLister"
        type="Spring.IocQuickStart.MovieFinder.MovieLister, Spring.IocQuickStart.MovieFinder">
    <!-- whoops, no MovieFinder is set (and this property is [Required]) -->
</object>
```

At runtime the following message will be generated by the Spring container

```text
Error creating context 'spring.root': Property 'MovieFinder' required for object 'MyMovieLister'
```

There is one last little piece of Spring configuration that is required to actually 'switch on' this behavior. Simply annotating the 'setter' properties of your classes is not enough to get this behavior. You need to enable a component that is aware of the `[Required]` attribute and that can process it appropriately.

This component is the `RequiredAttributeObjectPostProcessor` class. This is a special `IObjectPostProcessor` implementation that is `[Required]`-aware and actually provides the 'blow up if this required property has not been set' logic. It is very easy to configure; simply drop the following object definition into your Spring XML configuration.

```xml
<object type="Spring.Objects.Factory.Attributes.RequiredAttributeObjectPostProcessor, Spring.Core"/>
```

Finally, one can configure an instance of the `RequiredAttributeObjectPostProcessor` class to look for another `Attribute` type. This is great if you already have your own `[Required]`-style attribute. Simply plug it into the definition of a `RequiredAttributeObjectPostProcessor` and you are good to go. By way of an example, let's suppose you (or your organization / team) have defined an attribute called \[Mandatory]. You can make a `RequiredAttributeObjectPostProcessor` instance `[Mandatory]`-aware like so:

```xml
<object type="Spring.Objects.Factory.Attributes.RequiredAttributeObjectPostProcessor, Spring.Core">
  <property name="RequiredAttributeType" value="MyApp.Attributes.MandatoryAttribute, MyApp"/>
</object>
```

## Customizing configuration meta data with `IObjectFactoryPostProcessors` {#objects-factory-customizing-factory-postprocessors}

The next extension point that we will look at is the `Spring.Objects.Factory.Config.IObjectFactoryPostProcessor`. The semantics of this interface are similar to the `IObjectPostProcessor`, with one major difference. `IObjectFactoryPostProcessors` operate on; that is to say, the Spring IoC container will allow `IObjectFactoryPostProcessors` to read the configuration meta data and potentially change it before the container has actually instantiated any other objects. By implementing this interface, you will receive a callback after the all the object definitions have been loaded into the IoC container but before they have been instantiated. The signature of the interface is shown below

```csharp
public interface IObjectFactoryPostProcessor
{
  void PostProcessObjectFactory (IConfigurableListableObjectFactory factory);
}
```

You can configure multiple `IObjectFactoryPostProcessors` if you wish. You can control the order in which these `IObjectFactoryPostProcessors` execute by setting the 'Order' property (you can only set this property if the `IObjectFactoryPostProcessors` implements the `IOrdered` interface; if you write your own `IObjectFactoryPostProcessors` you should consider implementing the `IOrdered` interface too); consult the SDK docs for the `IObjectFactoryPostProcessors` and `IOrdered` interfaces for more details.

:::note

If you want to change the actual object instances (the objects that are created from the configuration meta data), then you rather need to use a `IObjectObjectPostProcessor` (described above in the section entitled [Customizing objects with `IObjectPostProcessors`](#objects-factory-customizing).

Also, `IObjectFactoryPostProcessors` are scoped per-container. This is only relevant if you are using container hierarchies. If you define a `IObjectFactoryPostProcessors` in one container, it will only do its stuff on the object definitions in that container. Object definitions in another container will not be post-processed by `IObjectFactoryPostProcessors` in another container, even if both containers are part of the same hierarchy.

:::

An object factory post-processor is executed manually (in the case of a `IObjectFactory`) or automatically (in the case of an `IApplicationContext`) to apply changes of some sort to the configuration meta data that defines a container. Spring.NET includes a number of pre-existing object factory post-processors, such as `PropertyResourceConfigurer` and `PropertyPlaceHolderConfigurer`, both described below and `ObjectNameAutoProxyCreator`, which is very useful for wrapping other objects transactionally or with any other kind of proxy, as described later in this manual.

In an `IObjectFactory`, the process of applying an `IObjectFactoryPostProcessor` is manual, and will be similar to this:

```csharp
XmlObjectFactory factory = new XmlObjectFactory(new FileSystemResource("objects.xml"));
// create placeholderconfigurer to bring in some property
// values from a Properties file
PropertyPlaceholderConfigurer cfg = new PropertyPlaceholderConfigurer();
cfg.setLocation(new FileSystemResource("ado.properties"));
// now actually do the replacement
cfg.PostProcessObjectFactory(factory);
```

<a id="objects-factory-autodetect-objectfactorypostprocessors"></a>This explicit registration step is not convenient, and this is one of the reasons why the various `IApplicationContext` implementations are preferred above plain `IObjectFactory` implementations in the vast majority of Spring-backed applications, especially when using `IObjectFactoryPostProcessors`.

An `IApplicationContext` will detect any objects which are deployed into it that implement the `ObjectFactoryPostProcessor` interface, and automatically use them as object factory post-processors, at the appropriate time. Nothing else needs to be done other than deploying these post-processor in a similar fashion to any other object.

:::note

Just as in the case of `IObjectPostProcessors`, you typically don't want to have `IObjectFactoryPostProcessors` marked as being lazily-initialized. If they are marked as such, then the Spring container will never instantiate them, and thus they won't get a chance to apply their custom logic. If you are using the 'default-lazy-init' attribute on the declaration of your \<objects/> element, be sure to mark your various `IObjectFactoryPostProcessor` object definitions with 'lazy-init="false"'.

:::

### Example: The `PropertyPlaceholderConfigurer` {#objects-factory-placeholderconfigurer}

The `PropertyPlaceholderConfigurer` is an excellent solution when you want to externalize a few properties from a file containing object definitions. This is useful to allow the person deploying an application to customize environment specific properties (for example database configuration strings, user names, and passwords), without the complexity or risk of modifying the main XML definition file or files for the container.

Variable substitution is performed on simple property values, lists, dictionaries, sets, constructor values, object type name, and object names in runtime object references. Furthermore, placeholder values can also cross-reference other placeholders.

Note that `IApplicationContext`s are able to automatically recognize and apply objects deployed in them that implement the `IObjectFactoryPostProcessor` interface. This means that as described here, applying a `PropertyPlaceholderConfigurer` is much more convenient when using an `IApplicationContext`. For this reason, it is recommended that users wishing to use this or other object factory postprocessors use an `IApplicationContext` instead of an `IObjectFactory`.

In the example below a data access object needs to be configured with a database connection and also a value for the maximum number of results to return in a query. Instead of hard coding the values into the main Spring.NET configuration file we use place holders, in the NAnt style of `${variableName}`, and obtain their values from `NameValueSections` in the standard .NET application configuration file. The Spring.NET configuration file looks like:

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
    </sectionGroup>
    <section name="DaoConfiguration" type="System.Configuration.NameValueSectionHandler"/>
    <section name="DatabaseConfiguration" type="System.Configuration.NameValueSectionHandler"/>
  </configSections>

  <DaoConfiguration>
    <add key="maxResults" value="1000"/>
  </DaoConfiguration>

  <DatabaseConfiguration>
    <add key="connection.string" value="dsn=MyDSN;uid=sa;pwd=myPassword;"/>
  </DatabaseConfiguration>

  <spring>
    <context>
      <resource uri="assembly://DaoApp/DaoApp/objects.xml"/>
    </context>
  </spring>

</configuration>
```

Notice the presence of two `NameValueSection`s in the configuration file. These name value pairs will be referred to in the Spring.NET configuration file. In this example we are using an embedded assembly resource for the location of the Spring.NET configuration file so as to reduce the chance of accidental tampering in deployment. This Spring.NET configuration file is shown below.

```xml
<objects xmlns="http://www.springframework.net"
         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://www.springframework.net
         http://www.springframework.net/xsd/spring-objects.xsd" >

  <object name="productDao" type="DaoApp.SimpleProductDao, DaoApp ">
    <property name="maxResults" value="${maxResults}"/>
    <property name="dbConnection" ref="myConnection"/>
  </object>

  <object name="myConnection" type="System.Data.Odbc.OdbcConnection, System.Data">
    <property name="connectionstring" value="${connection.string}"/>
  </object>

  <object name="appConfigPropertyHolder"
          type="Spring.Objects.Factory.Config.PropertyPlaceholderConfigurer, Spring.Core">
    <property name="configSections">
      <value>DaoConfiguration,DatabaseConfiguration</value>
    </property>
  </object>

</objects>
```

The values of `${maxResults}` and `${connection.string}` match the key names used in the two `NameValueSectionHandler`s `DaoConfiguration` and `DatabaseConfiguration`. The `PropertyPlaceholderConfigurer` refers to these two sections via a comma delimited list of section names in the `configSections` property. If you are using section groups, prefix the section group name, for example myConfigSection/DaoConfiguraiton.

The `PropertyPlaceholderConfigurer` class also supports retrieving name value pairs from other `IResource` locations. These can be specified using the `Location` and `Locations` properties of the `PropertyPlaceHolderConfigurer` class.

If there are properties with the same name in different resource locations the default behavior is that the last property processed overrides the previous values. This is behavior is controlled by the `LastLocationOverrides` property. True enables overriding while false will append the values as one would normally expect using `NameValueCollection.Add`.

:::note

In an ASP.NET environment you must specify the full, four-part name of the assembly when using a `NameValueFileSectionHandler`

```xml
<section name="hibernateConfiguration"
         type="System.Configuration.NameValueFileSectionHandler, System,
               Version=1.0.3300.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"/>
```

:::

#### Type, Ref, and Expression substitution

The PropertyPlaceholderConfigurer can be used to substitute type names, which is sometimes useful when you have to pick a particular implementation class at runtime. For example:

```xml
<object id="MyMovieFinder" type="${custom.moviefinder.type}"/>
```

If the class is unable to be resolved at runtime to a valid type, resolution of the object will fail once it is about to be created (which is during the `PreInstantiateSingletons()` phase of an `ApplicationContext` for a non-lazy-init object.)

Similarly you can replace 'ref' and 'expression' meta data, as shown below

```xml
<object id="TestObject" type="Simple.TestObject, MyAssembly">
  <property name="age" expression="${ageExpression}"/>
  <property name="spouse" ref="${spouse-ref}"/>
</object>
```

#### Replacement with Environment Variables {#objects-factory-placeholderconfigurer-envvars}

You may also use the value environment variables to replace property placeholders. The use of environment variables is controlled via the property `EnvironmentVariableMode`. This property is an enumeration of the type `EnvironmentVariablesMode` and has three values, Never, Fallback, and Override. `Fallback` is the default value and will resolve a property placeholder if it was not already done so via a value from a resource location. `Override` will apply environment variables before applying values defined from a resource location. `Never` will, quite appropriately, disable environment variable substitution. An example of how the `PropertyPlaceholderConfigurer` XML is modified to enable override usage is shown below

```xml
<object name="appConfigPropertyHolder"
        type="Spring.Objects.Factory.Config.PropertyPlaceholderConfigurer, Spring.Core">
        <property name="configSections" value="DaoConfiguration,DatabaseConfiguration"/>
        <property name="EnvironmentVariableMode" value="Override"/>
    </object>
</objects>
```

### Example: The `PropertyOverrideConfigurer` {#objects-factory-overrideconfigurer}

The `PropertyOverrideConfigurer`, another object factory post-processor, is similar to the `PropertyPlaceholderConfigurer`, but in contrast to the latter, the original definitions can have default values or no values at all for object properties. If an overriding configuration file does not have an entry for a certain object property, the default context definition is used.

Note that the object factory definition is *not* aware of being overridden, so it is not immediately obvious when looking at the XML definition file that the override configurer is being used. In case that there are multiple `PropertyOverrideConfigurer` instances that define different values for the same object property, the last one will win (due to the overriding mechanism).

The example usage is similar to when using `PropertyPlaceHolderConfigurer` except that the key name refers to the name given to the object in the Spring.NET configuration file and is suffixed via 'dot' notation with the name of the property For example, if the application configuration file is

```xml
<configuration>
  <configSections>
    <sectionGroup name="spring">
      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
    </sectionGroup>
    <section name="DaoConfigurationOverride" type="System.Configuration.NameValueSectionHandler"/>
  </configSections>

  <DaoConfigurationOverride>
    <add key="productDao.maxResults" value="1000"/>
  </DaoConfigurationOverride>

  <spring>
    <context>
      <resource uri="assembly://DaoApp/DaoApp/objects.xml"/>
    </context>
  </spring>

</configuration>
```

Then the value of 1000 will be used to overlay the value of 2000 set in the Spring.NET configuration file shown below

```xml
<objects xmlns="http://www.springframework.net"
         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://www.springframework.net http://www.springframework.net/xsd/spring-objects.xsd" >

    <object name="productDao" type="PropPlayApp.SimpleProductDao, PropPlayApp " >
      <property name="maxResults" value="2000"/>
      <property name="dbConnection" ref="myConnection"/>
      <property name="log" ref="daoLog"/>
    </object>

    <object name="daoLog" type="Spring.Objects.Factory.Config.LogFactoryObject, Spring.Core">
      <property name="logName" value="DAOLogger"/>
    </object>

    <object name="myConnection" type="System.Data.Odbc.OdbcConnection, System.Data">
      <property name="connectionstring">
        <value>dsn=MyDSN;uid=sa;pwd=myPassword;</value>
      </property>
    </object>

    <object name="appConfigPropertyOverride" type="Spring.Objects.Factory.Config.PropertyOverrideConfigurer, Spring.Core">
      <property name="configSections">
        <value>DaoConfigurationOverride</value>
      </property>
    </object>

</objects>
```

### Example: The `VariablePlaceholderConfigurer` {#objects-variablesource}

The `VariablePlaceholderConfigurer` is an evolution of the `PropertyPlaceHolderConfigurer`. Out of the box, Spring.NET supports a number of variable sources that allow users to obtain variable values from .NET configuration files, Java-style property files, environment variables, command line arguments, the registry and the new connection strings configuration section in .NET 2.0. It is possible to add your own variable sources to a `VariablePlaceholderConfigurer` by implementing the `IVariableSource` interface.

You use this by defining an instance of `Spring.Objects.Factory.Config.VariablePlaceholderConfigurer` in your configuration and set the property `VariableSource` to a single `IVariableSource` instance or the list property `VariableSources` to a list of `IVariableSource` instances. In the case of the same property defined in multiple `IVariableSource` implementations, the first one in the list that contains the property value will be used.

```xml
<object type="Spring.Objects.Factory.Config.VariablePlaceholderConfigurer, Spring.Core">
  <property name="VariableSources">
    <list>
      <object type="Spring.Objects.Factory.Config.PropertyFileVariableSource, Spring.Core">
        <property name="Location" value="~\application.properties" />
      </object>
      <object type="Spring.Objects.Factory.Config.ConfigSectionVariableSource, Spring.Core">
        <property name="SectionNames" value="CryptedConfiguration" />
      </object>
    </list>
  </property>
</object>
```

The variable sources that Spring.NET provides out of the box are described in the following sections.

#### `ConfigSectionVariableSource`

The `ConfigSectionVariableSource` allows you to define variables in a custom configuration section in your configuration file:

```xml
<!-- app.config: -->
<configuration>
  <configSections>
    <section name="DonConfiguration" type="System.Configuration.NameValueSectionHandler"/>
  </configSections>
  <DonConfiguration>
    <add key="don_name" value="Dick Whitman"/>
    <add key="don_age" value="41" />
  </DonConfiguration>
</configuration>

<!-- VariableSource configuration: -->
<object type="Spring.Objects.Factory.Config.ConfigSectionVariableSource, Spring.Core">
  <property name="SectionNames" value="DonConfiguration" />
</object>

<!-- consume variables: -->
<object type="Example.Person, Spring.IocQuickStart.VariableSources">
  <property name="Name" value="${don_name}" />
  <property name="Age" value="${don_age}" />
</object>
```

This is similar to using the `PropertyPlaceHolderConfigurer` described above.

By simply configuring the appropriate section, you can use the `ConfigSectionVariableSource` to retrieve variables from .NET's application settings and user settings. Assuming your application's root namespace is `MyApp`, then your application- and user settings can be loaded as variables by configuring the following variable sources:

```xml
<!-- From .net's ApplicationSettings: -->
<object type="Spring.Objects.Factory.Config.ConfigSectionVariableSource, Spring.Core">
  <property name="SectionNames" value="applicationSettings/MyApp.Properties.Settings" />
</object>

<!-- From .net's UserSettings: -->
<object type="Spring.Objects.Factory.Config.ConfigSectionVariableSource, Spring.Core">
  <property name="SectionNames" value="userSettings/MyApp.Properties.Settings" />
</object>
```

If you configured your application settings as such:

![The Settings page of a Visual Studio project, with the settings peggy_name, peter_name, peter_age and peggy_age](../assets/applicationsettings.png)

Then you can use `${peggy_name}`, `${peggy_age}`, `&{peter_name}` and `${peter_age}` as variables in your object definitions. They will be retrieved using the appropriate scope.

:::note

Changes to user settings during the lifetime of your application context will *not* be be visible to the `ConfigSectionVariableSource`. Although variables based on user settings will be resolved using user scope, variables will *only be resolved when the `VariablePlaceholderConfigurer` is initialized*: that is when the context is created. Any object (including lazy-loaded singletons and non-singletons) you retrieve from the context will have the variable values injected as they were when the context was loaded.

:::

#### `PropertyFileVariableSource`

A `PropertyFileVariableSource` allows to read properties defined in a Java-style property file as variables. Assume a file named `application.properties` in your application folder containing the following lines:

```text
joan_name=Joan Harris
joan_age=35
```

You can use the `${joan_name}` and `${joan_age}` variables in your object definitions if you configure the following variable source:

```xml
<object type="Spring.Objects.Factory.Config.PropertyFileVariableSource, Spring.Core">
  <property name="Location" value="~\application.properties" />               <!-- specify a single ...  -->
  <property name="Locations" value="~\file1.properties,~\file2.properties" /> <!-- or multiple locations -->
  <property name="IgnoreMissingResources" value="true"/>
</object>
```

:::note

The use of the `IgnoreMissingResources` property above will mean that if the property file is not found it will be silently ignored and the resolution will continue to the next variable source(s) of the `VariablePlaceholderConfigurer`.

:::

Within `PropertyFileVariableSource`s, precedence rules differ from the configuration of `VariableSource`s in the `VariablePlaceholderConfigurer`. When the same property occurs more than once in a property file, the value of the *last* entry will be used. Same goes for specifying the same variable in more than one location in a single `PropertyFileVariableSource`: the entry from the last file will be used.

#### `ConfigurableVariableSource`

A `ConfigurableVariableSource` allows you to define variables in-line in a variable source definition. To configure the variables `${midge_name}` and `${midge_age}`, you can use the following `ConfigurableVariableSource` definition:

```xml
<object type="Spring.Objects.Factory.Config.ConfigurableVariableSource, Spring.Core">
  <property name="Variables">
    <name-values>
      <add key="midge_name" value="Midge Daniels"/>
      <add key="midge_age" value="33"/>
    </name-values>
  </property>
</object>
```

#### `CommandLineArgsVariableSource`

You can use commandline arguments as a source for variables. Assume you issue the following command to start your application `myapp`:

```text
myapp /roger_name:"Roger Sterling" /roger_age:57
```

The following variable source configuration allows you to use `${roger_name}` and `${roger_age}` as variables:

```xml
<object type="Spring.Objects.Factory.Config.CommandLineArgsVariableSource, Spring.Core">
  <property name="ArgumentPrefix" value ="/" /> <!-- optional; default: "/" -->
  <property name="ValueSeparator" value=":" />  <!-- optional; default: ":" -->
</object>
```

#### `RegistryVariableSource`

Entries in the Windows registry can be used as variables. When your registry contains the key `HKEY_CURRENT_USER\MyKey` with entries `freddy_name` and `freddy_age`, then you can configure the following variable source to use `${freddy_name}` and `${freddy_age}` as variables:

```xml
<object type="Spring.Objects.Factory.Config.RegistryVariableSource, Spring.Core">
  <property name="Key" value="HKEY_CURRENT_USER\MyKey" />
</object>
```

:::note

The key must be present in the registry when the configuration is read, otherwise an `ObjectCreationException` will be thrown.

:::

#### `EnvironmentVariableSource`

You can configure an `EnvironmentVariableSource` to retrieve variables from environment variables available through [.NET's `System.Environment` class](http://msdn.microsoft.com/en-us/library/system.environment.aspx):

```xml
<object type="Spring.Objects.Factory.Config.EnvironmentVariableSource, Spring.Core" />
```

To resolve a variable named `${ken_name}`, the `EnvironmentVariableSource` will directly call `System.Environment.GetEnvironmentVariable("ken_name")`.

#### `ConnectionStringsVariableSource`

Visual Studio has support for configuring database connection strings in a `connectionStrings` section in your application configuration file. You can retrieve these connections as variables by configuring a `ConnectionStringsVariableSource`:

```xml
<object type="Spring.Objects.Factory.Config.ConnectionStringsVariableSource, Spring.Core" />
```

Assuming the following connection strings section in your application configuration file:

```xml
<connectionStrings>
  <add name="myConnection"
       connectionString="Data Source=myserver;Integrated Security=True;..."
       providerName="System.Data.SqlClient" />
</connectionStrings>
```

Then you would use the variables as in following object definition:

```xml
<object type="Example.MyClass, MyAssembly">
  <property name="ConnectionString" value="${myConnection.connectionString}" />
  <property name="ProviderName" value="${myConnection.providerName}" />
</object>
```

:::note

Append ".connectionString" to the connection name to get the connection string and append ".providerName" to the connection name to get the provider name.

:::

:::note

When adding a connection using Visual Studio's application settings user interface, your connection will be named similar to `MyApp.Properties.Settings.myConnection` and the corresponding variable name for the connection string would become `MyApp.Properties.Settings.myConnection.connectionString`.

:::

#### `SpecialFolderVariableSource`

The `SpecialFolderVariableSource` resolves the full path for variable names against special folders as defined by the `System.Environment.SpecialFolder` enumeration. Add it to your variable sources as:

```xml
<object type="Spring.Objects.Factory.Config.SpecialFolderVariableSource, Spring.Core" />
```

Now you can inject the full path to the current user's desktop, or to this machine's program files folders:

```xml
<object id="specials" type="Example.Specials, Spring.IocQuickStart.VariableSources">
  <property name="FullPathToDesktop" value="${Desktop}" />
  <property name="FullPathToPrgramFiles" value="${ProgramFiles}" />
</object>
```

Any entry in the [System.Environment.SpecialFolder](http://msdn.microsoft.com/library/system.environment.specialfolder.aspx) enumeration can be used as a variable name.

#### Custom `IVariableSource` implementations

The `IVariableSource` is the base interface for providing the ability to get the value of property placeholders (name-value) pairs from a variety of sources. The `IVariableSource` interface is shown below:

```csharp
public interface IVariableSource
{
  bool CanResolveVariable(string name);
  string ResolveVariable(string name);
}
```

This is a simple contract to implement if you should decide to create your own custom implementation. Look at the source code of the current implementations for some inspiration if you go that route. To register your own custom implementation, simply configure `VariablePlaceholderConfigurer` to refer to your class.

## Customizing instantiation logic using `IFactoryObjects` {#objects-factory-lifecycle-factoryobject}

The `Spring.Objects.Factory.IFactoryObject` interface is to be implemented by objects that *are themselves factories*.

The `IFactoryObject` interface is a point of pluggability into the Spring IoC containers instantiation logic. If you have some complex initialization code that is better expressed in C# as opposed to a (potentially) verbose amount of XML, you can create your own `IFactoryObject`, write the complex initialization inside that class, and then plug your custom `IFactoryObject` into the container.

The `IFactoryObject` interface provides one method and two (read-only) properties:

- `object GetObject()`: has to return an instance of the object this factory creates. The instance can possibly be shared (depending on whether this factory provides singletons or prototypes).
- `bool IsSingleton`: has to return `true` if this IFactoryObject returns singletons, `false` otherwise.
- `Type ObjectType`: has to return either the object type returned by the `GetObject()` method or `null` if the type isn't known in advance.

`IFactoryObject`

The IFactoryObject concept and interface is used in a number of places within the Spring Framework. Some examples of its use is described in [Setting a reference using the members of other objects and classes.](dependencies.md#objects-advancedproperty-setting) for the `PropertyRetrievingFactoryObject` and `FieldRetrievingFactoryObject`. An additional use of creating an custom IFactoryObject implementation is to retrieve an object from an embedded resource file and use it to set another objects dependency. An example of this is provided [here](http://jira.springframework.org/browse/SPRNET-133#action_19743).

Finally, there is sometimes a need to ask a container for an actual `IFactoryObject` instance itself, not the object it produces. This may be achieved by prepending the object id with '`&`' (sans quotes) when calling the `GetObject` method of the `IObjectFactory` (including `IApplicationContext`). So for a given `IFactoryObject` with an id of '`myObject`', invoking `GetObject("myObject")` on the container will return the product of the `IFactoryObject`, but invoking `GetObject("&myObject")` will return the `IFactoryObject` instance itself.

### IConfigurableFactoryObject

The `Spring.Objects.Factory.IConfigurableFactoryObject` interface inherits from `IFactoryObject` interface and adds the following property.

- `IObjectDefinition ProductTemplate` : Gets the template object definition that should be used to configure the instance of the object managed by this factory.

`IConfigurableFactoryObject` implementions you already have examples of in [Client-side](../web-services.md#client-side) are `WebServiceProxyFactory`.
