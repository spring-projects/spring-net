---
title: Create objects with a factory
description: Use static methods, methods of other objects and IFactoryObject when a constructor is not enough.
---

In code, call the factory in the method. In XML, name its method in `factory-method`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/FactoriesTests.cs#factories-classes[Connections.cs]

::::tabs[Call a factory]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/FactoriesTests.cs#factories-code{2}[ConnectionConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/factories.xml#factories-xml{2,8}[objects.xml]

For a static method, `type` is the class of the method, not of the result. For a method of another object, `factory-object` replaces `type`. `<constructor-arg>` holds the arguments of the method.

:::

::::

The method must be `public`. Its result is an object like any other: a singleton, which the container disposes. If the method doesn't exist, the start fails with `Cannot find matching factory method`.

If an object needs a new instance now and then, see [A new object each time](lifetimes.md#a-new-object-each-time).

## Write a factory object

When the creation needs settings of its own, implement [IFactoryObject](api:Spring.Objects.Factory.IFactoryObject). Many classes of Spring.NET are made this way:

<<< @/test/Spring/Spring.Documentation.Tests/Container/FactoriesTests.cs#factories-factory-object[ConnectionFactory.cs]

<<< @/test/Spring/Spring.Documentation.Tests/Container/factories-factory-object.xml#factories-factory-object-xml[objects.xml]

| You ask for | You get |
|---|---|
| `archive` | What the factory makes, here a `Connection` |
| `&archive` | The `ConnectionFactory` itself |

- `IsSingleton` decides whether `GetObject()` runs once or each time.
- `GetObject()` must not return `null`.
- The container doesn't dispose what the factory makes. [AbstractFactoryObject](api:Spring.Objects.Factory.Config.AbstractFactoryObject) does it for a singleton that is `IDisposable`.
- An `<object>` that names the class of a factory object, and has no `parent`, must be a singleton. A factory object can be a [prototype](lifetimes.md) if a method returns it, if it is a scanned `[Component]`, or if a child of its definition says so: `archive` is then what a new factory makes.
- A lookup by type doesn't find what a prototype factory makes; ask for it by name.

### In a configuration class

A call of the method gives the factory itself, like `&archive`. Get what the factory makes through a property:

<<< @/test/Spring/Spring.Documentation.Tests/Container/FactoriesTests.cs#factories-code-factory-object{8-10}[FactoryConfiguration.cs]

This is only for factory objects that come with a library. For your own creation code, a normal method is enough.

## Pass a method as a delegate

In XML, [DelegateFactoryObject](api:Spring.Objects.Factory.Config.DelegateFactoryObject) makes a delegate of a method. Here `PriceTag` needs a `Func<decimal, decimal>`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/factories-delegate.xml#factories-delegate{5-9}[objects.xml]

For a static method, set `TargetType` instead of `TargetObject`. In code, pass the method: `new PriceTag(discounts.Reduce)`.
