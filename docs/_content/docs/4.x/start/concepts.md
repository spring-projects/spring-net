---
title: Container, objects and definitions
description: The words that the rest of the documentation uses, and what happens when a container starts.
---

You describe objects. The container creates them. This page explains the few words that the other pages take for granted.

## The words

Object
: An instance that the container creates and keeps. It can be of any class; the class needs no base type and no attribute.

Definition
: The description of one object: its type, what goes into its constructor and properties, and how long it lives. You write definitions [in C#, in attributes or in XML](code-or-xml.md).

Name
: How you and other definitions find an object. A method's name in C#, the `id` in XML.

Container
: Holds the definitions and the objects. In code it is an `IApplicationContext`. "Application context" and "container" mean the same here.

Dependency
: An object that another one needs. The container passes it in. This is *dependency injection*.

## What happens at the start

```mermaid title="From definitions to objects"
flowchart LR
  accDescr: The container reads the definitions, creates the singletons in the order in which they need each other, and then answers requests.
  A[Read the definitions] --> B[Create the singletons<br/>and connect them]
  B --> C[Answer GetObject]
  C --> D[Dispose the singletons]
```

1. The container reads all definitions.
2. It creates every singleton that is not lazy, each one after what it needs. If the type or a dependency of one is missing, the application stops here, and not later in production. A mistake in a prototype or a lazy object shows when somebody first asks for it.
3. The application asks for its first object, and gets it with everything behind it.
4. When the container is disposed, it disposes the singletons that implement `IDisposable`.

An application normally has one container for as long as it runs. Creating it is expensive; asking it for an object is not.

## One object or many

An object is a *singleton* unless its definition says otherwise: everyone who asks gets the same one. It must therefore be safe to use from several threads.

A *prototype* is created again for each request. The container forgets it afterwards, so you dispose it yourself. In C# that is `[Scope(ObjectScope.Prototype)]` on the method, in XML `singleton="false"`.

## Ask rarely

Call `GetObject` once, where the application starts. Everything behind the first object gets its dependencies from the container. A class that calls the container itself is harder to test, and hides what it needs.

```csharp
var orders = context.GetObject<OrderService>();              // by type: exactly one must match
var archive = context.GetObject<OrderService>("archive");    // by name
```

## Find out more

The 3.x manual has the details, which are the same in 4.x: [dependencies](../../3.x/ioc-container/dependencies.md), [scopes](../../3.x/ioc-container/object-scopes.md) and [life cycle](../../3.x/ioc-container/object-lifecycle.md).
