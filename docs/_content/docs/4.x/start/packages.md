---
title: Choose the packages
description: What each NuGet package of version 4 does, and where it runs.
---

Start with `Spring.Core`. Add another package when you need what it does; each one brings the Spring.NET packages it depends on. The packages of version 4 also contain the documentation of their types, which your editor shows while you type.

:::caution[Until version 4 is released]
NuGet installs 3.1. `Spring.Scheduling.Quartz4` doesn't exist there, and a container in code has no `context.Register`: the [quick start](quick-start.md) has the line to use instead.
:::

## All packages of version 4

| Package | For | .NET 10 | .NET 8, 9 | .NET Framework 4.7.2 |
|---|---|:-:|:-:|:-:|
| `Spring.Core` | The container, expressions, validation, resources | Yes | Yes | Yes |
| `Spring.Aop` | Aspects, caching and retry | Yes | Yes | Yes |
| `Spring.Data` | Transactions and ADO.NET | Yes | Yes | Yes |
| `Spring.Data.NHibernate5` | NHibernate 5 sessions and transactions | Yes | Yes | Yes |
| `Spring.Messaging.Nms` | ActiveMQ and other NMS brokers | Yes | Yes | Yes |
| `Spring.Messaging` | MSMQ | See below | See below | Yes |
| `Spring.Scheduling.Quartz4` | Jobs with Quartz.NET 4 | Yes | No | No |
| `Spring.Scheduling.Quartz3` | Jobs with Quartz.NET 3; fixes only | Yes | Yes | Yes |
| `Spring.Testing.NUnit` | Tests with NUnit 5 | Yes | No | Yes |
| `Spring.Testing.Microsoft` | Tests with MSTest 4 | Yes | Yes | Yes |
| `Spring.Web` | Web Forms | No | No | Yes |
| `Spring.Web.Mvc5` | MVC 5 and Web API 2 | No | No | Yes |
| `Spring.Web.Conversation.NHibernate5` | NHibernate sessions over several web requests | No | No | Yes |

.NET 11 uses the builds for .NET 10. Microsoft ended its support for .NET 8 and 9 in November 2026.

`Spring.Messaging` installs on modern .NET, but [isn't tested there](../upgrade/what-differs.md#msmq). Treat it as a package for .NET Framework.

## What you add yourself

Spring.NET does not choose a driver for you. Some packages need one more:

| With | Add |
|---|---|
| `Spring.Data` | The driver of your database, for example `Microsoft.Data.SqlClient` or `Npgsql` |
| `Spring.Data.NHibernate5` | The same driver |
| `Spring.Messaging.Nms` | The client of your broker, such as `Apache.NMS.ActiveMQ` |
| Any | A logging provider, such as `Microsoft.Extensions.Logging.Console` |

[Connect to a database](../data/providers.md#names) lists the drivers and the names they have in the configuration. On .NET Framework, the older driver for SQL Server, `System.Data.SqlClient`, needs no package.

## Use one version

Keep all Spring.NET packages on the same version. They are built and tested together.

If you come from 3.x, some packages are missing from this list. [Replace what 4.0 removed](../upgrade/removed-packages.md) says what to use instead.
