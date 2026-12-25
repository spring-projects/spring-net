---
title: "Customizing the nature of an object"
description: "Run code when an object is created or destroyed, and let an object know its container."
---

<div id="objects-factory-nature"></div>

## Lifecycle interfaces {#objects-factory-lifecycle}

To interact with the container's management of the object lifecycle, you can implement the Spring `InitializingObject` and standard `System.IDisposable` interfaces. The container calls `AfterPropertiesSet()` method for the former and the `Dispose()` method for the latter, thus allowing you to do things upon the initialization and destruction of your objects. You can also achieve the same integration with the container without coupling your objects to Spring interfaces though the use of `init-method` and `destroy-method` object definition meta data.

Internally, Spring.NET uses implementations of the `IObjectPostProcessor` interface to process any call interfaces it can find and call the appropriate methods. If you need custom features or other lifecycle behavior Spring.NET does not offer out-of-the-box, you can implement an `IObjectPostProcessor` yourself. For more information see [Customizing objects with `IObjectPostProcessors`](container-extension-points.md#objects-factory-customizing).

### IInitializingObject / `init-method` {#objects-factory-lifecycle-initializingobject}

The `Spring.Objects.Factory.IInitializingObject` interface allows an object to perform initialization work after all the necessary properties on an object are set by the container. The `IInitializingObject` interface specifies a single method:

- `void AfterPropertiesSet()`: called after all properties have been set by the container. This method enables you to do checking to see if all necessary properties have been set correctly, or to perform further initialization work. You can throw *any* `Exception` to indicate misconfiguration, initialization failures, etc.

It is recommended that you do not use the `IInitializingObject` interface because it unnecessarily coupules the code to Spring. Alternatively, specify an POJO initialization method. In the case of XML-based configuration meta data, you use the `init-method` attribute to specify the name of the method that has a void no-argument signature. For example, the following definition:

```xml
<object id="exampleInitObject" type="Examples.ExampleObject" init-method="init"/>
```

```csharp
[C#]
public class ExampleObject
{
    public void Init()
    {
        // do some initialization work
    }
}
```

...is exactly the same as...

```xml
<object id="exampleInitObject" type="Examples.AnotherExampleObject"/>
```

```csharp
[C#]
public class AnotherExampleObject : IInitializingObject
{
    public void AfterPropertiesSet()
    {
        // do some initialization work
    }
}
```

... but does not couple the code to Spring.NET.

### IDisposable / `destroy-method` {#objects-factory-lifecycle-disposableobject}

Implementing the `System.IDisposable` interface allows an object to get a callback callback when the container containing it is destroyed. The `IDisposable` interface specifies a single method:

- `void Dispose()`: and is called on destruction of the container. This allows you to release any resources you are keeping in this object (such as database connections). You can throw *any* `Exception` here... however, any such `Exception` will not stop the destruction of the container - it will only get logged.v

Since the `IDisposable` interface resides in the core .NET library, it does not couple your class to Spring as in the case with the `IInitializingObject` interface. However, you may also specify a destruction method that is not tied to the `IDisposable` interface. In the case of XML-based configuration meta data, you use the `destroy-method` attribute to specify the name of the method that has a void no-argument signature. For example, the following definition:

```xml
<object id="exampleInitObject" type="Examples.AnotherExampleObject" />
```

```csharp
[C#]
public class AnotherExampleObject : IDisposable
{
    public void Dispose()
    {
        // do some destruction work
    }
}
```

### \[PostConstruct] and \[PreDestroy] attribute driven lifecycle management

The `InitDestroyAttributeObjectPostProcessor` recognizes lifecycle attributes such as \[PostConstruct] and \[PreDestroy]. Introduced in Spring.Net 2.0, the support for these attributes offers yet another alternative to those described in initialization callbacks and destruction callbacks. Provided that the `InitDestroyAttributeObjectPostProcessor` is registered within the Spring ApplicationContext, a method carrying one of these attributions is invoked at the same point in the lifecycle as the corresponding Spring lifecycle interface method or explicitly declared callback method. In the example below, the cache will be pre-populated upon initialization and cleared upon destruction.

The best way to illustrate the usage of this attribute is with an example.

```csharp
public class MovieLister
{
  [PostConstruct]
  public void Init()
  {
    // do some initialization here
  }

  [PreDestroy]
  public void Destroy()
  {
    // do some destruction here
  }

  ...
}
```

There is one last little piece of Spring configuration that is required to actually 'switch on' this behaviour. Simply annotating the methods of your classes is not enough to get this behaviour. You need to enable a component that is aware of the `[PostContrsuct]` and `[PreDestroy]` attribute and that can process it appropriately.

This component is the `InitDestroyAttributeObjectPostProcessor` class. This is a special `IObjectPostProcessor` implementation that is `[PostConstruct]`- and `[PreDestroy]`-aware and actually provides the lifecycle logic. It is very easy to configure; simply drop the following object definition into your Spring XML configuration.

```xml
<object type="Spring.Objects.Factory.Attributes.InitDestroyAttributeObjectPostProcessor, Spring.Core"/>
```

Finally, you can configure an instance of the `InitDestroyAttributeObjectPostProcessor` class to look for other Attribute types. Simply plug it into the definition of a `InitDestroyAttributeObjectPostProcessor` and you are good to go, see example below:

```xml
<object type="Spring.Objects.Factory.Attributes.InitDestroyAttributeObjectPostProcessor, Spring.Core">
  <property name="InitAttributeType" value="MyApp.Attributes.InitAttribute, MyApp"/>
  <property name="DestroyAttributeType" value="MyApp.Attributes.DisposeAttribute, MyApp"/>
</object>
```

### Default initialization and destroy methods

When you write initialization and destroy method callbacks that do not use the Spring-specific IInitializingObject and IDisposable callback interfaces, you typically write methods with names such as `Init()`, `Initialize()`, `Dispose()`, and so on. Ideally, the names of such lifecycle callback methods are standardized across a project so that all developers use the same method names and ensure consistency.

You can configure the Spring container to look for named initialization and destroy callback method names on every object. This means that you, as an application developer, can write your application classes and use an initialization callback called `Init()`, without having to configure an `init-method="Init"` attribute with each object definition. The Spring IoC container calls that method when the object is created (and in accordance with the standard lifecycle callback contract described previously). This feature also enforces a consistent naming convention for initialization and destroy method callbacks.

Suppose that your initialization callback methods are named `Init()` and destroy callback methods are named `Destroy()`. Your class will resemble the class in the following example.

```csharp
public class DefaultBlogService : IBlogService
{
  private IBlogDao _blogDao;

  public void Init()
  {
      if (_blogDao == null) {
          throw new InvalidOperationException("The [_blogDao] property must be set.");
      }
  }

  public void Destroy()
  {
    // do some destruction work
  }
}
```

```xml
<objects default-init-method="Init"
         defauly-destroy-method="Destroy">

  <object id="BlogService" class="Examples.DefaultBlogService">
      <property name="_blogDao" ref="BlogDao" />
  </object>

</objects>
```

The presence of the `default-init-method` attribute on the top-level `<objects/>` element attribute causes the Spring IoC container to recognize a method called `Init` on objects as the initialization method callback. When an object is created and assembled, if the object class has such a method, it is invoked at the appropriate time. If the object does not have such a method an `ObjectCreationException` is thrown. To prevent this for objects that do not have such a method you need to define an empty `init-method=""` and/or `destroy-method=""` attributes on the object itself.

Where existing object classes already have callback methods that are named at variance with the convention, you can override the default by specifying (in XML, that is) the method name using the `init-method` and `destroy-method` attributes on the `<object/>` itself.

The Spring container guarantees that a configured initialization callback is called immediately after an object is supplied with all dependencies. Thus the initialization callback is called on the raw object reference, which means that AOP interceptors and so forth are not yet applied to the object. A target object is fully created first, then an AOP proxy (for example) with its interceptor chain is applied. If the target object and the proxy are defined separately, your code can even interact with the raw target object, bypassing the proxy. Hence, it would be inconsistent to apply the interceptors to the Init method, because doing so would couple the lifecycle of the target object with its proxy/interceptors and leave strange semantics when your code interacts directly to the raw target object.

## IApplicationContextAware and IObjectNameAware {#objects-factory-aware}

When an `IApplicationContext` creates a class that implements the `IApplicationContextAware` interface, the class is provided with a reference to that `IApplicationContext`.

```csharp
public interface IApplicationContextAware
{
    IApplicationContext ApplicationContext { set; }
}
```

Thus objects can manipulate programmatically the `IApplicationContext` that created them, through the `IApplicationContext` interface, or by casting the reference to a known subclass of this interface, such as `IConfigurableApplicationContext`, which exposes additional functionality. One use would be the programmatic retrieval of other objects. Sometimes this capability is useful; however, in general you should avoid it, because it couples the code to Spring and does not follow the Inversion of Control style, where collaborators are provided to objects as properties. Other methods of the `IApplicationContext` provide access to file resources, publishing application events, and accessing a `IMessageSource`. These additional features are described in [The `IApplicationContext`](application-context.md)

### IObjectNameAware {#objects-factory-aware-objectnameaware}

When an `IApplicationContext` creates a class that implements the `Spring.Objects.Factory.IObjectNameAware` interface, the class is provided with a reference to the name defined in its associated object definition.

```csharp
public interface IObjectNameAware
{
    string ObjectName { set; }
}
```

The callback is invoked after population of normal object properties but before an initialization callback such as `IInitializingObject` 's AfterPropertiesSet method or a custom initialization method is invoked.
