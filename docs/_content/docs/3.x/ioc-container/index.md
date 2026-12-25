---
title: "The IoC container"
description: "How the Inversion of Control container creates, configures and connects the objects of an application."
---

<div id="objects"></div>

## In this chapter

- [Introduction](introduction.md): What Inversion of Control is, and the interfaces of the container.
- [Container overview](container-overview.md): Configure, create and use a container, and define and name objects in it.
- [Dependencies](dependencies.md): Inject values, collections and other objects through constructors, properties and methods.
- [Object Scopes](object-scopes.md): How many instances of an object the container creates, and how long they live.
- [Type conversion](type-conversion.md): How the strings of the configuration become the types of your properties.
- [Customizing the nature of an object](object-lifecycle.md): Run code when an object is created or destroyed, and let an object know its container.
- [Object definition inheritance](object-definition-inheritance.md): Reuse the configuration of one object definition in others.
- [Interacting with the container](interacting-with-the-container.md): Get objects from an IObjectFactory, and tell a factory object from its product.
- [Container extension points](container-extension-points.md): Extend the container with object post-processors, factory post-processors and factory objects.
- [The `IApplicationContext`](application-context.md): What IApplicationContext adds to IObjectFactory.
- [Configuration of IApplicationContext](application-context-configuration.md): Register parsers, resource handlers, type aliases and type converters in the application configuration file.
- [Added functionality of the `IApplicationContext`](application-context-features.md): Context hierarchies, message sources, resources and events of an application context.
- [Customized behavior in the ApplicationContext](application-context-customization.md): The interfaces that an application context calls on the objects it manages.
- [Configuration of ApplicationContext without using XML](configuration-without-xml.md): Fill a GenericApplicationContext with definitions that do not come from XML.
- [Service Locator access](service-locator.md): Reach the container from code that it did not create.
- [Stereotype attributes](stereotype-attributes.md): Mark the role of a class with attributes such as \[Repository] and \[Service].
