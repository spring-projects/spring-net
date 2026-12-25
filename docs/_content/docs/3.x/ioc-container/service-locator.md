---
title: "Service Locator access"
description: "Reach the container from code that it did not create."
---

<div id="objects-servicelocator"></div>

The majority of the code inside an application is best written in a Dependency Injection (Inversion of Control) style, where that code is served out of an `IObjectFactory` or `IApplicationContext` container, has its own dependencies supplied by the container when it is created, and is completely unaware of the container. However, there is sometimes a need for singleton (or quasi-singleton) style access to an `IObjectFactory` or `IApplicationContext`. For example, third party code may try to construct a new object directly without the ability to force it to get these objects out of the IObjectFactory. Similarly, nested user control components in a WinForms application are created inside the generated code in InitializeComponent. If this user control would like to obtain references to objects contained in the container it can use the service locator style approach and 'reach out' from inside the code to obtain the object it requires. (Note support for DI in WinForms is under development.)

The `Spring.Context.Support.ContextRegistry` class allows you to obtain a reference to an `IApplicationContext` via a static locator method. The `ContextRegistry` is initialized when creating an `IApplicationContext` through use of the `ContextHandler` discussed previously. The simple static method `GetContext()` can then be used to retrieve the context. Alternatively, if you create an `IApplicationContext` though other means you can register it with the `ContextRegistry` via the method `void RegisterContext(IApplicationContext context)` in the start-up code of your application. Hierarchical context retrieval is also supported though the use of the `GetContext(string name)` method, for example:

```csharp
IApplicationContex ctx = ContextRegistry.GetContext("mySubContext");
```

This would retrieve the nested context for the context configuration shown previously.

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

Do not call ContextRegistry.GetContext within a constructor as it will result in and endless recursion. (This is scheduled to be fixed in 1.1.1) In this case it is quite likely you can use the IApplicationContextAware interface and then retrieve other objects in a service locator style inside an initialization method.

The `ContextRegistry.Clear()` method will remove all contexts. On .NET 2.0, this will also call the ConfigurationManager's RefreshSection method so that the Spring context configuration section will be reread from disk when it is retrieved again. Note that in a web application RefeshSection will not work as advertised and you will need to touch the web.config files to reload a configuration.
