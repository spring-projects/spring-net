---
title: Add an interface to an object
description: Give an object a second interface and its state, without changing the class.
---

An introduction lets a proxy implement an interface that your class doesn't have. A second object, the *mixin*, answers its methods. If you can change the class, implement the interface there instead: it is clearer.

Here, products become archivable:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/IntroductionTests.cs#introductions-mixin[Archivable.cs]

Name the mixin in `IntroductionNames`:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/IntroductionTests.cs#introductions-configuration{8,15}[ProductConfiguration.cs]

The product now has both interfaces:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/IntroductionTests.cs#introductions-program

The mixin is a prototype, so that each product has a state of its own. As a singleton it would be shared, and archiving the coffee would archive the tea.

Named like this, the mixin answers every interface that it implements, base interfaces included, even one that your class implements, too.

If the mixin needs the product, let it implement `ITargetAware`. The proxy is then assigned to `TargetProxy`.

## For many objects

With [automatic proxies](auto-proxy.md), use a [`DefaultIntroductionAdvisor`](api:Spring.Aop.Support.DefaultIntroductionAdvisor). `Matches` chooses the classes; without it, every object of the container gets the interface:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/IntroductionTests.cs#introductions-many[ArchivableAdvisor.cs]

The advisor names the interface that it introduces. The mixin also answers the interfaces that this one derives from, except those that your class implements: your class answers them.

:::caution[All objects share the mixin]
The advisor has one `Archivable` for all products. This way suits mixins without state.
:::
