---
title: Spring.NET
description: Spring.NET is a community-maintained port of the ideas of the Java Spring Framework to .NET.
layout: theme/home.html
hero:
  title: Spring.NET creates and connects the objects of your .NET application.
  text: "It is a community-maintained port of the ideas of the Java Spring Framework to .NET. It is in maintenance: it gets fixes, security updates and support for new .NET versions."
  actions:
    - { label: Quick start, link: /docs/4.x/start/quick-start/ }
    - { label: Read the docs, link: /docs/4.x/ }
# The tag v3.1.0 is of 2026-08-09. PLACEHOLDER: a data file or the release workflow should fill this in.
release:
  name: Spring.NET 3.1.0
  text: is the latest release, of August 9, 2026.
  install: dotnet add package Spring.Core
  label: Release notes
  link: https://github.com/spring-projects/spring-net/releases/tag/v3.1.0
features_title: What is in it
# From the package READMEs under src/Spring. PLACEHOLDER: the linked pages are stubs.
features:
  - { title: Dependency injection, link: /docs/3.x/ioc-container/, text: "A container that builds your objects from C# or XML and hands each one what it needs." }
  - { title: Expressions, link: /docs/3.x/expressions/, text: "A small language to read and set object values in configuration, and to validate them." }
  - { title: Aspects, link: /docs/3.x/aop/, text: "Proxies that run your code around method calls, for logging, security or caching." }
  - { title: Transactions, link: /docs/3.x/transactions/, text: "Transactions declared with an attribute or in XML, with one model for ADO.NET and NHibernate." }
  - { title: ADO.NET, link: /docs/3.x/ado-net/, text: "AdoTemplate opens and closes connections, maps rows and builds parameters." }
  - { title: NHibernate, link: /docs/3.x/orm/, text: "Session factories, sessions and transactions of NHibernate 5, managed by the container." }
  - { title: Messaging and scheduling, link: /docs/3.x/messaging-activemq/, text: "Templates and listeners for ActiveMQ and MSMQ, and jobs run by Quartz.NET." }
  - { title: Tests, link: /docs/3.x/testing/, text: "Test classes for NUnit and MSTest that load the container and roll back the database." }
works_title: How it works
works:
  - { title: Write plain classes, text: "A class asks for what it needs in its constructor. It does not have to know Spring.NET.", code: "public OrderService(IOrderRepository repository)" }
  - { title: Describe the objects, text: "Say which objects exist and what each one gets, in C# or in XML.", code: '<object id="OrderService" type="Shop.OrderService, Shop">' }
  - { title: Ask for the first one, text: "The container creates it with everything behind it, and keeps it for the next caller.", code: "context.GetObject<OrderService>()" }
---

<!-- Both tabs were compiled and run against Spring.Core 3.1.0 on .NET 10 (design/sample). -->

::::tabs[Configuration]

:::tab[Code]

```csharp
[Configuration]
public class ShopConfiguration
{
    [ObjectDef]
    public virtual IOrderRepository OrderRepository()
        => new SqlOrderRepository();

    [ObjectDef]
    public virtual OrderService OrderService()
        => new OrderService(OrderRepository());
}

var context = new CodeConfigApplicationContext();
context.ScanAllAssemblies();
context.Refresh();
```

:::

:::tab[XML]

```xml
<objects xmlns="http://www.springframework.net">

  <object id="OrderRepository"
          type="Shop.SqlOrderRepository, Shop" />

  <object id="OrderService"
          type="Shop.OrderService, Shop">
    <constructor-arg ref="OrderRepository" />
  </object>

</objects>
```

```csharp
var context = new XmlApplicationContext("file://objects.xml");
```

:::

::::

<div class="wiring" role="img" aria-label="OrderService gets a SqlOrderRepository through the interface IOrderRepository"><b>OrderService</b><i>IOrderRepository</i><b>SqlOrderRepository</b></div>
<p class="wiring-note">Either way, the container builds these two objects and connects them.</p>

<!-- hero -->

## Where it runs

<!-- From the TargetFrameworks of the projects in src/Spring on main (4.x). -->

Version 4 is in development. Its packages support these frameworks:

| Packages | .NET 10 | .NET Framework 4.7.2 | .NET Standard 2.0 |
|---|---|---|---|
| Core, Aop, Data, Data.<wbr>NHibernate5 | Yes | Yes | Yes |
| Messaging, Messaging.Nms | Yes | Yes | Yes |
| Scheduling.Quartz3 | Yes | Yes | Yes |
| Scheduling.Quartz4 | Yes | No | No |
| Testing.Microsoft | Yes | Yes | Yes |
| Testing.NUnit | Yes | Yes | No |
| Web, Web.Mvc5, Web.Conversation.<wbr>NHibernate5 | No | Yes | No |

.NET 8 and .NET 9 use the .NET Standard 2.0 packages.

## Which documentation to read

For the release you can install today, read the [3.x manual](/docs/3.x/). For what is coming, read the [4.x docs](/docs/4.x/). Questions are welcome in the [discussions](https://github.com/spring-projects/spring-net/discussions).
