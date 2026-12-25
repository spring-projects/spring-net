---
title: "Customized behavior in the ApplicationContext"
description: "The interfaces that an application context calls on the objects it manages."
---

<div id="objects-context-customization"></div>

The `IObjectFactory` already offers a number of mechanisms to control the lifecycle of objects deployed in it (such as marker interfaces like `IInitializingObject` and `System.IDisposable`, their configuration only equivalents such as `init-method` and `destroy-method`) attributes in an XmlObjectFactory configuration, and object post-processors. In an `IApplicationContext`, all of these still work, but additional mechanisms are added for customizing behavior of objects and the container.

## The `IApplicationContextAware` marker interface {#objects-context-applicationcontextaware}

All marker interfaces available with ObjectFactories still work. The `IApplicationContext` does add one extra marker interface which objects may implement, `IApplicationContextAware`. An object which implements this interface and is deployed into the context will be called back on creation of the object, using the interface's `ApplicationContext` property, and provided with a reference to the context, which may be stored for later interaction with the context.

## The `IObjectPostProcessor` {#objects-context-objectpostprocessor}

Object post-processors are classes which implement the `Spring.Objects.Factory.Config.IObjectPostProcessor` interface, have [already](container-extension-points.md#objects-factory-customizing) been mentioned. It is worth mentioning again here though, that post-processors are much more convenient to use in `IApplicationContext`s than in plain `IObjectFactory` instances. In an `IApplicationContext`, any deployed object which implements the above marker interface is automatically detected and registered as an object post-processor, to be called appropriately at creation time for each object in the factory.

## The `IObjectFactoryPostProcessor` {#objects-context-objectfactorypostprocessor}

Object factory post-processors are classes which implement the `Spring.Objects.Factory.Config.IObjectFactoryPostProcessor` interface, have [already](container-extension-points.md#objects-factory-customizing-factory-postprocessors) been mentioned. It is worth mentioning again here though, that object factory post-processors are much more convenient to use in `IApplicationContext`s. In an `IApplicationContext`, any deployed object which implements the above marker interface is automatically detected as an object factory post-processor, to be called at the appropriate time.

## The `PropertyPlaceholderConfigurer` {#objects-context-placeholderconfigurer}

The `PropertyPlaceholderConfigurer` has [already](container-extension-points.md#objects-factory-placeholderconfigurer) been described in the context of its use within an `IObjectFactory`. It is worth mentioning here though, that it is generally more convenient to use it with an `IApplicationContext`, since the context will automatically recognize and apply any object factory post-processors, such as this one, when they are simply deployed into it like any other object. There is no need for a manual step to execute it.
