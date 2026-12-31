---
title: Change objects as the container creates them
description: Write a post-processor that sees every new object, or one that changes the definitions before.
---

Write a class that implements [`IObjectPostProcessor`](api:Spring.Objects.Factory.Config.IObjectPostProcessor), and define it like any other object. The container then passes it every object that it creates.

This one gives a currency to all objects that ask for one:

<<< @/test/Spring/Spring.Documentation.Tests/Container/ExtendTests.cs#extend-object{9,13,16}[CurrencyPostProcessor.cs]

The container uses what the methods return. That can be another object, such as a proxy.

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/ExtendTests.cs#extend-configuration{5}[ShopConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/extend.xml#extend-xml{1-3}[objects.xml]

:::

::::

## What to know

- Return the object that you got when there is nothing to change. If a method returns `null`, the creation fails with an `ObjectCreationException`.
- Several post-processors run in the order of their definitions. `IOrdered` has no effect on them.
- An object that a post-processor depends on is created before it, and is not passed to it. Give it few dependencies.
- In code, `[Autowired]` and `[Value]` stay `null` in the configuration class that creates a post-processor, without an error. Use a class of its own for it.
- What a [factory object](factories.md) makes gets only the second call, `PostProcessAfterInitialization`.
- The container calls it for prototypes on each request, from any thread. Keep no state in it.

To run code around the *calls* of a method, you need no post-processor of your own: [let the container create the proxies](../aspects/auto-proxy.md).

## Change definitions instead

An [`IObjectFactoryPostProcessor`](api:Spring.Objects.Factory.Config.IObjectFactoryPostProcessor) runs once, when all definitions are read and no normal object exists. This one makes every report lazy:

<<< @/test/Spring/Spring.Documentation.Tests/Container/ExtendTests.cs#extend-factory{9}[LazyReports.cs]

Define it in the same way. The classes that replace `${…}` in [settings](settings.md) work like this.

- Do not call `GetObject` in it. The object would be created too early, before the post-processors for objects are there.
- Their order can be set: those with `IPriorityOrdered` run first, then those with `IOrdered`, then the rest.
