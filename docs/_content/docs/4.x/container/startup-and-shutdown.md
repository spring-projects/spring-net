---
title: Run code at start and at the end
description: Run a method after the container has set up an object, and another one before the container ends.
---

Put `[PostConstruct]` on the method for the start, and implement `IDisposable` for the end:

<!-- snippet: startup-and-shutdown-class title="ProductCache.cs" {3,6} -->
```csharp title="ProductCache.cs" {3,6}
public class ProductCache : IDisposable
{
    [PostConstruct]
    public void Load() => Console.WriteLine("loaded");

    public void Dispose() => Console.WriteLine("disposed");
}
```
<!-- endsnippet -->

`[PostConstruct]` is in the namespace `Spring.Objects.Factory.Attributes`. The container calls `Load()` when the object has all its dependencies, and `Dispose()` when the container itself [is disposed](index.md#dispose-it). It does so for singletons. A [prototype](lifetimes.md) gets only the first call.

If you can't change the class, name its methods:

::::tabs[Name the methods]

:::tab[Code]

<!-- snippet: startup-and-shutdown-names title="ServerConfiguration.cs" {1} -->
```csharp title="ServerConfiguration.cs" {1}
[ObjectDef(InitMethod = "Open", DestroyMethod = "Close")]
public virtual LegacyServer Server() => new LegacyServer();
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: startup-and-shutdown-xml title="objects.xml" {4,9} -->
```xml title="objects.xml" {4,9}
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context">

  <context:attribute-config /> <!-- for [PostConstruct] and [PreDestroy] -->

  <object id="cache" type="Shop.Startup.ProductCache, Shop" />

  <object id="server" type="Shop.Startup.LegacyServer, Shop"
          init-method="Open" destroy-method="Close" />

</objects>
```
<!-- endsnippet -->

Without `<context:attribute-config/>`, `[PostConstruct]` is ignored, and there is no error.

:::

::::

## Order

| | At the start | At the end |
|---|---|---|
| 1 | Constructor, then properties | `[PreDestroy]` |
| 2 | `[PostConstruct]` | `IDisposable.Dispose()` |
| 3 | `IInitializingObject.AfterPropertiesSet()` | `DestroyMethod` |
| 4 | `InitMethod` | |

Objects are disposed in the reverse order of their creation. With constructor injection, an object therefore ends before the ones it uses.

:::caution[Properties can turn the order around]
An object that gets another one through a property, in XML or with `[Autowired]`, can be disposed after it. If its `Dispose()` still needs the other object, use the constructor, or add `depends-on="database"` in XML or `[DependsOn("Database")]` on the `[ObjectDef]` method.
:::

## Errors

| What happens | Result |
|---|---|
| A method for the start throws | The start fails, and the objects that exist are disposed |
| `InitMethod` is misspelt | The start fails |
| `DestroyMethod` is misspelt | Nothing is called, and there is no error |
| A method for the end throws | The exception is only [logged](logging.md), and the others are still disposed |

## Async methods

The container never waits for a `Task`. An `async` method with `[PostConstruct]` is still running when the program continues, and its exceptions are lost. An object that has only `IAsyncDisposable` isn't disposed.

Do async work after the start, in the program or in a hosted service of the [Generic Host](host.md).
