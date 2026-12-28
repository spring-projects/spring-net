---
title: Start a container
description: Create a container from code or XML, get objects from it, and dispose it at the end.
---

Create a context, which is the container, start it with your configuration, and ask it for the first object. The classes here come from the [Quick start](../start/quick-start.md).

::::tabs[Start a container]

:::tab[Code]

<!-- snippet: container-code title="Program.cs" {3} -->
```csharp title="Program.cs" {3}
using var context = new CodeConfigApplicationContext();
context.Register<ShopConfiguration>();
context.Refresh();

var orders = context.GetObject<OrderService>();
```
<!-- endsnippet -->

`Refresh()` starts the container, once: a second call fails. Add everything before it. The methods of a configuration class that comes later are ignored, without an error.

`Register` needs version 4, which is [not released yet](../start/packages.md). It also takes classes with `[Component]`, and [several at once](scanning.md#name-the-types). To find classes instead of naming them, [scan an assembly](scanning.md).

:::

:::tab[XML]

<!-- snippet: container-xml title="Program.cs" -->
```csharp title="Program.cs"
using var context = new XmlApplicationContext("file://~/objects.xml");

var orders = context.GetObject<OrderService>();
```
<!-- endsnippet -->

The constructor reads the file and starts the container.

:::

::::

The start creates all [singletons](lifetimes.md), so a mistake in one of them shows at once. A mistake in a prototype or a lazy object shows when something asks for it. The exception names the object, and for XML also the file and the line. When the start fails, the objects that exist by then are disposed.

Start one container when the program starts, and keep it until the end.

## Choose the class

| You have | Use |
|---|---|
| Classes with [`[Configuration]`](code-configuration.md) or [`[Component]`](scanning.md) | [CodeConfigApplicationContext](api:Spring.Context.Support.CodeConfigApplicationContext) |
| [XML files](xml-configuration.md) | [XmlApplicationContext](api:Spring.Context.Support.XmlApplicationContext) |
| Both | Either one: [mix them](../start/code-or-xml.md#mix-them) |
| A `<spring>` section in [App.config](../reference/xml-app-config.md) | `ContextRegistry.GetContext()` |
| A Generic Host or ASP.NET Core | [The container as a service of the host](host.md) |

## Get objects

| Call | Gives |
|---|---|
| `GetObject<OrderService>()` | The only object of this type. It throws when there is none, or more than one |
| `GetObject<OrderService>("orderService")` | The object with this name. Upper and lower case matter |
| `GetObjects<IOrderRepository>()` | All objects of this type, in a dictionary by name |
| `ContainsObject("orderService")` | Whether the name exists |

Do this where the program starts, for the first object. All others [ask for what they need](injection.md) in their constructor, and know nothing of the container.

## Dispose it

`Dispose()`, or `using`, disposes the singletons and runs their [methods for the end](startup-and-shutdown.md). Nothing does this for you when the process ends.

Don't use the container afterwards. It doesn't refuse, but creates new objects that nobody disposes.

## Reach it from anywhere

Code that the container didn't create, such as a static method in an old application, can find it in a registry:

<!-- snippet: container-registry title="Program.cs" -->
```csharp title="Program.cs"
ContextRegistry.RegisterContext(context); // once, after the start

var orders = ContextRegistry.GetContext().GetObject<OrderService>();
```
<!-- endsnippet -->

Disposing the container removes it from the registry.

## Give it a parent

`new XmlApplicationContext(parent, "file://~/orders.xml")` creates a child container. The child finds the objects of its parent, but the parent doesn't find those of the child. Disposing the child leaves the parent alone.

What acts on every object is not inherited. A child applies its own [post-processors](extend.md) and subscribes its own [event listeners](events.md), not those of the parent. So a placeholder configurer, an auto proxy creator, `tx:attribute-driven` or `<context:attribute-config/>` in the parent leaves the objects of the child as they are. Define it in the child as well, for example in a file that both import.
