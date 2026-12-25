---
title: Choose the packages
description: What each NuGet package of version 4 does, and where it runs.
---

Start with `Spring.Core`. Add another package when you need what it does; each one brings the Spring.NET packages it depends on.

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

`Spring.Messaging` installs on modern .NET, but use it there only after your own tests: see [MSMQ](../upgrade/what-differs.md#msmq).

## What you add yourself

Spring.NET does not choose a driver for you. Some packages need one more:

| With | Add |
|---|---|
| `Spring.Data` | The driver of your database: on modern .NET for example `Microsoft.Data.SqlClient` or `Npgsql`. For .NET Framework, see below |
| `Spring.Data.NHibernate5` | The same driver |
| `Spring.Messaging.Nms` | The client of your broker, such as `Apache.NMS.ActiveMQ` |
| Any | A logging provider, such as `Microsoft.Extensions.Logging.Console` |

On .NET Framework, the driver for SQL Server is part of the framework (`System.Data.SqlClient`). `Microsoft.Data.SqlClient` and current versions of Npgsql are not in the list of providers there: [describe them yourself](../upgrade/what-differs.md#database-providers) in a file `dbProviders.xml`.

## Use one version

Keep all Spring.NET packages on the same version. They are built and tested together.

If you come from 3.x, some packages are missing from this list. [Replace what 4.0 removed](../upgrade/removed-packages.md) says what to use instead.
