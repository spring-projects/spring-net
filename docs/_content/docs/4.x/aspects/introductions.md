---
title: Add an interface to an object
description: Give an object a second interface and its state, without changing the class.
---

An introduction lets a proxy implement an interface that your class doesn't have. A second object, the *mixin*, answers its methods. If you can change the class, implement the interface there instead: it is clearer.

Here, products become archivable:

<!-- snippet: introductions-mixin title="Archivable.cs" -->
```csharp title="Archivable.cs"
public interface IArchivable
{
    bool Archived { get; set; }
}

// IAdvice is empty. It marks the class as something that a proxy can use.
public class Archivable : IArchivable, AopAlliance.Aop.IAdvice
{
    public bool Archived { get; set; }
}
```
<!-- endsnippet -->

Name the mixin in `IntroductionNames`:

<!-- snippet: introductions-configuration title="ProductConfiguration.cs" {8,15} -->
```csharp title="ProductConfiguration.cs" {8,15}
using Spring.Aop.Framework;
using Spring.Context.Attributes;
using Spring.Objects.Factory.Support;

[Configuration]
public class ProductConfiguration
{
    [ObjectDef, Scope(ObjectScope.Prototype)]
    public virtual Archivable Archivable() => new();

    [ObjectDef]
    public virtual ProxyFactoryObject Coffee() => new()
    {
        Target = new Product("coffee"),
        IntroductionNames = ["Archivable"]
    };
}
```
<!-- endsnippet -->

The product now has both interfaces:

<!-- snippet: introductions-program -->
```csharp
var coffee = context.GetObject<IProduct>("Coffee");
((IArchivable) coffee).Archived = true;
```
<!-- endsnippet -->

The mixin is a prototype, so that each product has a state of its own. As a singleton it would be shared, and archiving the coffee would archive the tea.

If the mixin needs the product, let it implement `ITargetAware`. The proxy is then assigned to `TargetProxy`.

## For many objects

With [automatic proxies](auto-proxy.md), use a [`DefaultIntroductionAdvisor`](api:Spring.Aop.Support.DefaultIntroductionAdvisor). `Matches` chooses the classes; without it, every object of the container gets the interface:

<!-- snippet: introductions-many title="ArchivableAdvisor.cs" -->
```csharp title="ArchivableAdvisor.cs"
public class ArchivableAdvisor() : DefaultIntroductionAdvisor(new Archivable(), typeof(IArchivable))
{
    public override bool Matches(Type type) => typeof(IProduct).IsAssignableFrom(type);
}
```
<!-- endsnippet -->

:::caution[All objects share the mixin]
The advisor has one `Archivable` for all products. This way suits mixins without state.
:::
