---
title: "Object Scopes"
description: "How many instances of an object the container creates, and how long they live."
---

<div id="objects-factory-scopes"></div>

When you create an object definition, you create a *recipe* for creating actual instances of the class defined by that object definition. The idea that an object definition is a recipe is important, because it means that, as with a class, you can create many object instances from a single recipe.

You can control not only the various dependencies and configuration values that are to be plugged into an object that is created from a particular object definition, but also the *scope* of the objects created from a particular object definition. This approach powerful and flexible in that you can *choose* the scope of the objects you create through configuration instead of having to bake in the scope of an object at the .NET class level. Ob jects can be defined to be deployed in one of a number of scopes: out of the box, the Spring Framework supports five scopes, three of which are available only if you use a web-aware `IApplicationContext`.

The following scopes supported. Support for user defined custom scopes is planned for Spring .NET 2.0.

**Object Scopes**

| Scope | Description |
| --- | --- |
| singleton | Scopes a single object definition to a single object instance per Spring IoC container. |
| prototype | Scopes a single object definition to any number of object instances. |
| request | Scopes a single object definition to the lifecycle of a single HTTP request; that is, each and every HTTP request has its own instance of an object created off the back of a single object definition. Only valid in the context of a web-aware Spring ApplicationContext. |
| session | Scopes a single object definition to the lifecycle of a HTTP Session. Only valid in the context of a web-aware Spring ApplicationContext. |
| application | Scopes a single object definition to the lifecycle of a web application. Only valid in the context of a web-aware Spring ApplicationContext. |

## The singleton scope {#objects-factory-scopes-singleton}

Singleton scoped objects have only one shared instance of an object managed by the container. All request for objects with an id or ids matching that object definition result in that one specific object instance being returned by the Spring container.

To put it another way, when you define an object definition and it is scoped as a singleton, the Spring IoC container creates exactly one instance of the object defined by that object definition. This single instance is stored in a cache of such singleton object, and all subsequent requests and references for that named object return the cached object.

Spring's concept of a singleton differns from the Singleton pattern as defined in the Gang of Four (GoF) patterns book. The GoF Singleton hard-codes the scope of an object such that one *and only one* instance of a particular class is created per ApplicationDomain. The scope of the Spring singleton is best described as *per container and per object*. This means that if you define one object for a particular class in a single Spring container, then the Spring container creates one *and only one* instance of the class defined by that object definition. The singleton scope is the default scope in Spring. To define an object as a singleton in XML, you would write, for example:

```xml
<object id="accountService" type="MyApp.DefaultAccountService, MyApp"/>

<!-- the following is equivalent, though redundant (singleton scope is the default) -->
<object id="accountService" type="MyApp.DefaultAccountService, MyApp" singleton="true"/>
```

## The prototype scope {#objects-factory-scopes-prototype}

The non-singleton, prototype scope of object deployment results in the creation of a *new object instance* every time a request for that specific object is made. That is, the object is injected into another object or you request through a `GetObject()` method call on the container. As a rule use the prototype scope for all objects that are stateful and the singleton scope for stateless objects.

The following examples defines an object as a prototype in XML:

```xml
<object id="exampleObject" type="Examples.ExampleObject, ExamplesLibrary" singleton="false"/>
```

:::note

The `<singleton/>` attribute was introduced Spring 1.0 as there were only two types of scopes, singleton and prototype. The element singleton=true refers to singleton scope and singleton=false refers to prototype scope. In Spring 1.1 the additional web scopes were introduced along with the new elment 'scope'.

:::

In contrast to the other scopes, Spring does not manage the complete lifecycle of a prototype object: the container instantiates, configures, decorates and otherwise assembles a prototype object, hands it to the client, with no further record of that prototype instance. Thus, although *initialization* lifecycle callback methods are called on all objects regardless of scope, in the case of prototypes, configured *destruction* lifecycle callbacks are *not* called. The client code must clean up prototype-scoped objects and release any expensive resources that the prototype object(s) are holding. To get the Spring container to release resources held by prototype-scoped objects, try using a custom [object post processor](container-extension-points.md#objects-factory-customizing) which would hold a reference to the objects that need to be cleaned up.

In some respects, the Spring container's role in regard to a prototype-scoped object is a replacement for the C# 'new' operator. All lifecycle management past that point must be handled by the client. (For details on the lifecycle of an object in the Spring container, see [Lifecycle interfaces](object-lifecycle.md#objects-factory-lifecycle).

## Singleton objects with prototype-object dependencies {#objects-factory-scopes-sing-prot-interaction}

When you use singleton-scoped objects with dependencies on prototype objects, be aware that *dependencies are resolved at instantiation time*. Thus if you dependency-inject a prototype-scoped objects into a singleton-scoped object, a new prototype object is instantiated and then dependency-injected into the singleton object. The prototype instance is the sole instance that is ever supplied to the singleton-scoped object.

However, suppose you want the singleton-scoped object to acquire a new instance of the prototype-scoped object repeatedly at runtime. You cannot dependency-inject a prototype-scoped object into your singleton object, because that injection occurs only once, when the Spring container is instantiating the singleton object and resolving and injecting its dependencies. If you need a new instance of a prototype object at runtime more than once, see [Method injection](dependencies.md#objects-method-injection).

## Request, session and web application scopes

The [request](../web-framework/object-scopes.md), [session](../web-framework/object-scopes.md) and [application](../web-framework/object-scopes.md) scopes are *only* available if you use a web-aware Spring `IApplicationContext` implementation, such as `WebApplicationContext`. If you use these scopes with regular Spring IoC containers such as the `XmlApplicationContext`, you will get an exception complaining about an unknown object scope.

Please refer to the [web documentation on object scopes](../web-framework/object-scopes.md) for more information.
