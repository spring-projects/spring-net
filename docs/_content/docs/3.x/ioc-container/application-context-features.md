---
title: "Added functionality of the IApplicationContext"
description: "Context hierarchies, message sources, resources and events of an application context."
---

<div id="context-functionality"></div>

As already stated in the previous section, the `IApplicationContext` has a couple of features that distinguish it from the `IObjectFactory`. Let us review them one-by-one.

## Context Hierarchies {#context-functionality-hierarchy}

You can structure the configuration information of application context into hierarchies that naturally reflect the internal layering of your application. As an example, abstract object definitions may appear in a parent application context configuration file, possibly as an embedded assembly resource so as not to invite accidental changes.

```xml
<spring>
  <context>
    <resource uri="assembly://MyAssembly/MyProject/root-objects.xml"/>
    <context name="mySubContext">
      <resource uri="file://objects.xml"/>
    </context>
  </context>
</spring>
```

The nesting of `context` elements reflects the parent-child hierarchy you are creating. The nesting can be to any level though it is unlikely one would need a deep application hierarchy. The xml file must contain the `<objects>` as the root name. Another example of a hierarchy, but using sections in the application configuration file is shown below.

```xml
<configSections>
  <sectionGroup name="spring">
    <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
    <section name="objects" type="Spring.Context.Support.DefaultSectionHandler, Spring.Core" />
    <sectionGroup name="child">
      <section name="objects" type="Spring.Context.Support.DefaultSectionHandler, Spring.Core" />
    </sectionGroup>
  </sectionGroup>
</configSections>

<spring>

  <context name="ParentContext">
    <resource uri="config://spring/objects"/>
    <context name="ChildContext">
      <resource uri="config://spring/child/objects"/>
    </context>
  </context>

  <objects xmlns="http://www.springframework.net">

    ...

  </objects>

  <child>
    <objects xmlns="http://www.springframework.net">

      ...

    </objects>
  </child>

</spring>
```

As a reminder, the `type` attribute of the context tag is optional and defaults to `Spring.Context.Support.XmlApplicationContext`. The name of the context can be used in conjunction with the service locator class, `ContextRegistry`, discussed in [Service Locator access](service-locator.md)

## Using `IMessageSource` {#context-functionality-messagesource}

The `IApplicationContext` interface extends an interface called `IMessageSource` and provides localization (i18n or internationalization) services for text messages and other resource data types such as images. This functionality makes it easier to use .NET's localization features at an application level and also offers some performance enhancements due to caching of retrieved resources. Together with the `NestingMessageSource`, capable of hierarchical message resolving, these are the basic interfaces Spring.NET provides for localization. Let's quickly review the methods defined there:

- `string GetMessage(string name)`: retrieves a message from the `IMessageSource` and using CurrentUICulture.
- `string GetMessage(string name, CultureInfo cultureInfo)`: retrieves a message from the `IMessageSource` using a specified culture.
- `string GetMessage(string name, params object[] args)`: retrieves a message from the `IMessageSource` using a variable list of arguments as replacement values in the message. The CurrentUICulture is used to resolve the message.
- `string GetMessage(string name, CultureInfo cultureInfo, params object[] args)`: retrieves a message from the `IMessageSource` using a variable list of arguments as replacement values in the message. The specified culture is used to resolve the message.
- `string GetMessage(string name, string defaultMessage, CultureInfo culture, params object[] arguments)`: retrieves a message from the `IMessageSource` using a variable list of arguments as replacement values in the message. The specified culture is used to resolve the message. If no message can be resolved, the default message is used.
- `string GetMessage(IMessageSourceResolvable resolvable, CultureInfo culture)` : all properties used in the methods above are also wrapped in a class - the `MessageSourceResolvable`, which you can use in this method.
- `object GetResourceObject(string name)`:Get a localized resource object, i.e. Icon, Image, etc. given the resource name. The CurrentUICulture is used to resolve the resource object.
- `object GetResourceObject(string name, CultureInfo cultureInfo)`:Get a localized resource object, i.e. Icon, Image, etc. given the resource name. The specified culture is used to resolve the resource object.
- `void ApplyResources(object value, string objectName, CultureInfo cultureInfo)`: Uses a ComponentResourceManager to apply resources to all object properties that have a matching key name. Resource key names are of the form objectName.propertyName

When an `IApplicationContext` gets loaded, it automatically searches for an `IMessageSource` object defined in the context. The object has to have the name `messageSource`. If such an object is found, all calls to the methods described above will be delegated to the message source that was found. If no message source was found, the `IApplicationContext` checks to see if it has a parent containing a similar object, with a similar name. If so, it uses that object as the `IMessageSource`. If it can't find any source for messages, an empty `StaticMessageSource` will be instantiated in order to be able to accept calls to the methods defined above.

:::caution[Fallback behavior]

The fallback rules for localized resources seem to have a bug that is fixed by applying Service Pack 1 for .NET 1.1. This affects the use of IMessageSource.GetMessage methods that specify CultureInfo. The core of the issue in the .NET BCL is the method ResourceManager.GetObject that accepts CultureInfo.

:::

Spring.NET provides two `IMessageSource` implementations. These are `ResourceSetMessageSource` and `StaticMessageSource`. Both implement `IHierarchicalMessageSource` to resolve messages hierarchically. The `StaticMessageSource` is hardly ever used but provides programmatic ways to add messages to the source. The `ResourceSetMessageSource` is more interesting and an example is provided for in the distribution and discussed more extensively in the [IoC Quickstarts](../ioc-quickstarts.md) section. The `ResourceSetMessageSource` is configured by providing a list of `ResourceManager`s. When a message code is to be resolved, the list of ResourceManagers is searched to resolve the code. For each `ResourceManager` a `ResourceSet` is retrieved and asked to resolve the code. Note that this search does not replace the standard hub-and-spoke search for localized resources. The ResourceManagers list specifies the multiple 'hubs' where the standard search starts.

```xml
<object name="messageSource" type="Spring.Context.Support.ResourceSetMessageSource, Spring.Core">
  <property name="resourceManagers">
    <list>
       <value>Spring.Examples.AppContext.MyResource, Spring.Examples.AppContext</value>
    </list>
  </property>
</object>
```

You can specify the arguments to construct a ResourceManager as a two part string value containing the base name of the resource and the assembly name. This will be converted to a ResourceManager via the `ResourceManagerConverter` TypeConverter. This converter can be similarly used to set a property on any object that is of the type `ResourceManager.` You may also specify an instance of the `ResourceManager` to use via an object reference. The convenience class `Spring.Objects.Factory.Config.ResourceManagerFactoryObject` can be used to conveniently create an instance of a ResourceManager.

```xml
<object name="myResourceManager" type="Spring.Objects.Factory.Config.ResourceManagerFactoryObject, Spring.Core">
  <property name="baseName">
    <value>Spring.Examples.AppContext.MyResource</value>
  </property>
  <property name="assemblyName">
    <value>Spring.Examples.AppContext</value>
  </property>
</object>
```

In application code, a call to `GetMessage` will retrieve a properly localized message string based on a code value. Any arguments present in the retrieved string are replaced using `String.Format` semantics. The ResourceManagers, ResourceSets and retrieved strings are cached to provide quicker lookup performance. The key 'HelloMessage' is contained in the resource file with a value of `Hello {0} {1}`. The following call on the application context will return the string `Hello Mr. Anderson`. *Note* that the caching of ResourceSets is via the concatenation of the ResourceManager base name and the CultureInfo string. This combination must be unique.

```csharp
string msg = ctx.GetMessage("HelloMessage",
                            new object[] {"Mr.", "Anderson"},
                            CultureInfo.CurrentCulture );
```

It is possible to chain the resolution of messages by passing arguments that are themselves messages to be resolved giving you greater flexibility in how you can structure your message resolution. This is achieved by passing as an argument a class that implements `IMessageResolvable` instead of a string literal. The convenience class `DefaultMessageResolvable` is available for this purpose. As an example if the resource file contains a key name `error.required` that has the value '`{0} is required {1}`' and another key name `field.firstname` with the value '`First name`'. The following code will create the string '`First name is required dude!`'

```csharp
string[] codes = {"field.firstname"};
DefaultMessageResolvable dmr = new DefaultMessageResolvable(codes, null);
ctx.GetMessage("error.required",
        new object[] { dmr, "dude!" },
                CultureInfo.CurrentCulture ));
```

The examples directory in the distribution contains an example program, `Spring.Examples.AppContext`, that demonstrates usage of these features.

The `IMessageSourceAware` interface can also be used to acquire a reference to any `IMessageSource` that has been defined. Any object that is defined in an `IApplicationContext` that implements the `IMessageSourceAware` interface will be injected with the application context's `IMessageSource` when it (the object) is being created and configured.

## Using resources within Spring.NET {#context-functionality-resources}

A lot of applications need to access resources. Resources here, might mean files, but also news feeds from the Internet or normal web pages. Spring.NET provides a clean and transparent way of accessing resources in a protocol independent way. The `IApplicationContext` has a method (`GetResource(string)`) to take care of this. Refer to [Introduction](../resources.md#objects-iresource) for more information on the string format to use and the `IResource` abstraction in general.

## Loosely coupled events {#context-functionality-pubsub}

The Eventing Registry allows developers to utilize a loosely coupled event wiring mechanism. By decoupling the event publication and the event subscription, most of the mundane event wiring is handled by the IoC container. Event publishers can publish their event to a central registry, either all of their events or a subset based on criteria such as delegate type, name, return value, etc... Event subscribers can choose to subscribe to any number of published events. Subscribers can subscriber to events based on the type of object exposing them, allowing one subscriber to handle all events of a certain type without regards to how many different instances of that type are created.

The `Spring.Objects.Events.IEventRegistry` interface represents the central registry and defines publish and subscribe methods.

- `void PublishEvents( object sourceObject )`: publishes all events of the source object to subscribers that implement the correct handler methods.
- `void Subscribe(object subscriber )`: The subscriber receives all events from the source object for which it has matching handler methods.
- `void Subscribe(object subscriber, Type targetSourceType )`: The subscriber receives all events from a source object of a particular type for which it has matching handler methods.
- `void Unsubscribe(object subscriber )`: Unsubscribe all events from the source object for which it has matching handler methods.
- `void Unsubscribe(object subscriber, Type targetSourceType )`: Unsubscribe all events from a source object of a particular type for which it has matching handler methods.

`IApplicationContext` implements this interface and delegates the implementation to an instance of `Spring.Objects.Events.Support.EventRegistry`. You are free to create and use as many EventRegistries as you like but since it is common to use only one in an application, `IApplicationContext` provides convenient access to a single instance.

Within the `example/Spring/Spring.Examples.EventRegistry` directory you will find an example on how to use this functionality. When you open up the project, the most interesting file is the EventRegistryApp.cs file. This application loads a set of object definitions from the application configuration file into an `IApplicationContext` instance. From there, three objects are loaded up: one publisher and two subscribers. The publisher publishes its events to the `IApplicationContext` instance:

```csharp
// Create the Application context using configuration file
IApplicationContext ctx = ContextRegistry.GetContext();

// Gets the publisher from the application context
MyEventPublisher publisher = (MyEventPublisher)ctx.GetObject("MyEventPublisher");

// Publishes events to the context.
ctx.PublishEvents( publisher );
```

One of the two subscribers subscribes to all events published to the `IApplicationContext` instance, using the publisher type as the filter criteria.

```csharp
// Gets first instance of subscriber
MyEventSubscriber subscriber = (MyEventSubscriber)ctx.GetObject("MyEventSubscriber");

// Gets second instance of subscriber
MyEventSubscriber subscriber2 = (MyEventSubscriber)ctx.GetObject("MyEventSubscriber");

// Subscribes the first instance to the any events published by the type MyEventPublisher
ctx.Subscribe( subscriber, typeof(MyEventPublisher) );
```

This will wire the first subscriber to the original event publisher. Anytime the event publisher fires an event, (`publisher.ClientMethodThatTriggersEvent1();`) the first subscriber will handle the event, but the second subscriber will not. This allows for selective subscription, regardless of the original prototype definition.

## Event notification from `IApplicationContext` {#context-functionality-events}

Event handling in the `IApplicationContext` is provided through the `IApplicationEventListener` interface that contains the single method `void HandleApplicationEvent( object source, ApplicationEventArgs applicationEventArgs )`. Classes that implement the `IApplicationEventListener` interface are automatically registered as a listener with the `IApplicationContext`. Publishing an event is done via the context's `PublishEvent( ApplicationEventArgs eventArgs )` method. This implementation is based on the traditional *Observer* design pattern.

The event argument type, `ApplicationEventArgs`, adds the time of the event firing as a property. The derived class `ContextEventArgs` is used to notify observers on the lifecycle events of the application context. It contains a property `ContextEvent Event` that returns the enumeration `Refreshed` or `Closed.`. The `Refreshed` enumeration value indicated that the `IApplicationContext` was either initialized or refreshed. Initialized here means that all objects are loaded, singletons are pre-instantiated and the `IApplicationContext` is ready for use. The `Closed` is published when the `IApplicationContext` is closed using the `Dispose()` method on the `IConfigurableApplicationContext` interface. Closed here means that singletons are destroyed.

Implementing custom events can be done as well. Simply call the `PublishEvent` method on the `IApplicationContext`, specifying a parameter which is an instance of your custom event argument subclass.

Let's have a look at an example. First, the `IApplicationContext`:

```xml
<object id="emailer" type="Example.EmailObject">
    <property name="blackList">
        <list>
            <value>black@list.org</value>
            <value>white@list.org</value>
            <value>john@doe.org</value>
        </list>
    </property>
</object>

<object id="blackListListener" type="Example.BlackListNotifier">
    <property name="notificationAddress">
        <value>spam@list.org</value>
    </property>
</object>
```

and then, the actual objects:

```csharp
public class EmailObject : IApplicationContextAware {

    // the blacklist
    private IList blackList;

    public IList BlackList
    {
      set { this.blackList = value; }
    }

    public IApplicationContext ApplicationContext
    {
      set { this.ctx = value; }
    }

    public void SendEmail(string address, string text) {
        if (blackList.contains(address))
        {
            BlackListEvent evt = new BlackListEvent(address, text);
            ctx.publishEvent(evt);
            return;
        }
        // send email...
    }
}

public class BlackListNotifier : IApplicationEventListener
{

    // notification address
    private string notificationAddress;

    public string NotificationAddress
    {
      set { this.notificationAddress = value; }
    }

    public void HandleApplicationEvent(ApplicationEvent evt)
    {
        if (evt instanceof BlackListEvent)
        {
            // notify appropriate person
        }
    }
}
```
