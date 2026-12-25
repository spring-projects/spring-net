---
title: "The IApplicationContext"
description: "What IApplicationContext adds to IObjectFactory."
---

<div id="context-introduction"></div>

While the `Spring.Objects` namespace provides basic functionality for managing and manipulating objects, often in a programmatic way, the `Spring.Context` namespace introduces the `IApplicationContext` interface, which enhances the functionality provided by the `IObjectFactory` interface in a more *framework-oriented style*. Many users will use ApplicationContext in a completely declarative fashion, not even having to create it manually, but instead relying on support classes such as the .NET configuration section handlers such as ContextHandler and WebContextHandler together to declaratively define the ApplicationContext and retrieve it though a ContextRegistry. (Of course it is still possible to create an `IApplicationContext` Programatically).

The basis for the context module is the `IApplicationContext` interface, located in the `Spring.Context` namespace. Deriving from the `IObjectFactory` interface, it provides all the functionality of the `IObjectFactory`. To be able to work in a more framework-oriented fashion, using layering and hierarchical contexts, the `Spring.Context` namespace also provides the following functionality

- *Loading of multiple (hierarchical) contexts*, allowing some of them to be focused and used on one particular layer, for example the web layer of an application.
- *Access to localized resources* at the application level by implementing `IMessageSource`.
- *Uniform access to resources* that can be read in as an InputStream, such as URLs and files by implementing `IResourceLoader`
- *Loosely Coupled Event Propagation*. Publishers and subscribers of events do not have to be directly aware of each other as they register their interest indirectly through the application context.

## IObjectFactory or IApplicationContext?

Short version: use an *`IApplicationContext`* unless you have a really good reason for not doing so. For those of you that are looking for slightly more depth as to the 'but why' of the above recommendation, keep reading.

As the `IApplicationContext` includes all the functionality the object factory via its inheritance of the `IObjectFactory` interface, it is generally recommended to be used over the `IObjectFactory` except for a few limited situations where memory consumption might be critical. This may become more important if the .NET Compact Framework is supported. The history of `IObjectFactory` comes from the Spring Java framework, where the use of Spring in Applets was a concern to reduce memory consumption. However, for most 'typical' enterprise applications and systems, the `IApplicationContext` is what you will want to use. Spring generally makes heavy use of the `IObjectPostProcessor` extension point (to effect proxying and suchlike), and if you are using just a plain `IObjectFactory` then a fair amount of support such as transactions and AOP will not take effect (at least not without some extra steps on your part), which could be confusing because nothing will actually be wrong with the configuration.

Find below a feature matrix that lists what features are provided by the `IObjectFactory` and `IApplicationContext` interfaces (and attendant implementations). The following sections describe functionality that `IApplicationContext` adds to the basic `IObjectFactory` capabilities in a lot more depth than the said feature matrix.)

<div id="context-introduction-ctx-vs-objectfactory-feature-matrix"></div>

**Feature Matrix**

| Feature | `IObjectFactory` | `IApplicationContext` |
| --- | --- | --- |
| Object instantiation/wiring | Yes | Yes |
| Automatic `IObjectPostProcessor` registration | No | Yes |
| Automatic `IObjectFactoryPostProcessor` registration | No | Yes |
| Convenient `IMessageSource` access | No | Yes |
| `ApplicationEvent` publication | No | Yes |
| Singleton service locator style access | No | Yes |
| Declarative registration of custom resource protocol handler, XML Parsers for object definitions, and type aliases | No | Yes |
