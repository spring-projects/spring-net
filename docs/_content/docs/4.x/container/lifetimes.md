---
title: Choose a lifetime
description: One object for all, or a new one each time - and how a singleton gets a new object whenever it needs one.
---

An object is a singleton unless you say otherwise: the container creates it at the start, gives the same one to everybody, and disposes it at the end.

| Lifetime | Created | Disposed by the container |
|---|---|---|
| Singleton | Once, at the start | Yes |
| Lazy singleton | Once, when something needs it | Yes |
| Prototype | Each time something asks for it | **No** |

::::tabs[Choose a lifetime]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/LifetimesTests.cs#lifetimes-code{4,7,10}[BasketConfiguration.cs]

`[Scope]` and `[Lazy]` are in the namespace `Spring.Context.Attributes`, `ObjectScope` in `Spring.Objects.Factory.Support`. Both attributes work the same on a class with `[Component]`.

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/lifetimes.xml#lifetimes-xml{2,3}[objects.xml]

:::

::::

All threads share a singleton, and the container doesn't lock it. Keep nothing in its fields that belongs to one customer or one call.

A lazy object is created at the start after all if a singleton needs it.

Who asks for a prototype has to dispose it.

## A new object each time

:::caution[A prototype in a constructor is created once]
A singleton that gets a prototype through its constructor or a property keeps that one object as long as it lives.
:::

Pass a way to create it instead:

::::tabs[A new object each time]

:::tab[Code]

Ask for a function:

<<< @/test/Spring/Spring.Documentation.Tests/Container/LifetimesTests.cs#lifetimes-func-class{1}[Checkout.cs]

Pass the method itself, without `()`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/LifetimesTests.cs#lifetimes-func[BasketConfiguration.cs]

:::

:::tab[XML]

Declare an abstract method that returns the object:

<<< @/test/Spring/Spring.Documentation.Tests/Container/LifetimesTests.cs#lifetimes-lookup-class{3}[XmlCheckout.cs]

The container implements it:

<<< @/test/Spring/Spring.Documentation.Tests/Container/lifetimes.xml#lifetimes-lookup{2}[objects.xml]

The method may also be `virtual`. It must be `public` or `protected`.

:::

::::

## Web requests and sessions

`ObjectScope.Request` and `ObjectScope.Session` work in [web applications on .NET Framework](../net-framework/web-scopes.md). Everywhere else, ASP.NET Core included, such an object is a singleton: all users share it, and there is no error.
