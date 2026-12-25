---
title: Spring.NET 4.x
description: Where to start with Spring.NET 4.x, and what is still only in the 3.x manual.
---

Spring.NET creates the objects of a .NET application and connects them. It also adds behaviour around their methods, such as transactions, and has helpers for databases, messaging, scheduling and tests.

:::note[Version 4 is not released yet]
Its documentation is published early so that you can plan the upgrade. The packages you can install today are version 3.1.
:::

## Start here

| You want to | Read |
|---|---|
| Know whether Spring.NET is for you | [When to use Spring.NET, and when not](start/when-to-use.md) |
| See it run | [Quick start](start/quick-start.md) |
| Upgrade an application from 3.x | [Choose your upgrade path](upgrade/index.md) |
| Leave .NET Framework | [Move from .NET Framework to modern .NET](upgrade/to-modern-dotnet.md) |
| Look up a type | [API reference](/docs/4.x/api/) |

## Not written yet for 4.x

Most of the features are the same in 3.x and 4.x. Until they have a page here, read the 3.x manual:

- [The container](../3.x/ioc-container/index.md), [configuration in code](../3.x/codeconfig-application-context.md) and [its attributes](../3.x/codeconfig-attributes.md)
- [Aspects](../3.x/aop/index.md) and the [ready-made ones](../3.x/aspect-library.md)
- [Expressions](../3.x/expressions/index.md) and [validation](../3.x/validation.md)
- [Transactions](../3.x/transactions/index.md), [ADO.NET](../3.x/ado-net/index.md) and [NHibernate](../3.x/orm.md)
- [NMS and ActiveMQ](../3.x/messaging-activemq.md), [scheduling](../3.x/scheduling.md) and [tests](../3.x/testing.md)
- [Web Forms](../3.x/web-framework/index.md), for .NET Framework only

That manual was written for .NET Framework. Where version 4 or modern .NET differs, the pages under [Upgrade](upgrade/index.md) say so.

## For AI tools

Every page of the documentation, except the API reference, has a Markdown copy at its own address followed by `index.html.md`. [`/llms.txt`](/llms.txt) lists those of version 4.
