---
title: The examples, and how to run them
description: The example programs in the repository, what each one shows and needs, and the command that starts it.
---

The repository has a small program for most parts of Spring.NET. You need the .NET 10 SDK:

```sh
git clone https://github.com/spring-projects/spring-net.git
cd spring-net
```

The commands in the guides start in this folder, the root of the repository. The folders in the table are below `examples/Spring`. In one of them, enter `dotnet run`, or `dotnet test` for the two database examples:

| Guide | Shows | Needs | Folder |
|---|---|---|---|
| [Movie finder](movie-finder.md) | A first container | | `Spring.IoCQuickStart.MovieFinder/src` |
| [Application context](application-context.md) | Messages, resources | Windows | `Spring.IoCQuickStart.AppContext/src` |
| [Event registry](event-registry.md) | Loosely coupled events | | `Spring.IoCQuickStart.EventRegistry/src` |
| [XML to code](xml-to-code.md) | Both configurations | | `Spring.CodeConfig.Migration/src/SpringApp` |
| [Aspects](aspects-step-by-step.md) | Seven ways to a proxy | | `Spring.AopQuickStart/src/Spring.AopQuickStart.Step1` to `Step7` |
| [ADO.NET](ado-net.md) | Queries | SQL Server | `Spring.DataQuickStart` |
| [Transactions](transactions.md) | Commit, rollback | SQL Server | `Spring.TxQuickStart` |
| [Messaging](nms.md) | Queues, topics | ActiveMQ; Windows for the client | `Spring.NmsQuickStart/src/Spring/Spring.NmsQuickStart.Server`, then `.Client` |
| [Quartz 3](quartz.md) | Scheduled jobs | | `Spring.Scheduling.Quartz.Example/src` |

SQL Server and ActiveMQ run in Docker; the guides have the commands. The console programs end when you press Enter.

The code is older in style than version 4. Each guide says what you would write today.

## Examples for .NET Framework

[SpringAir](../net-framework/springair.md), `Spring.WebQuickStart`, `Spring.Mvc5QuickStart`, `Spring.Data.NHibernate.Northwind`, `Spring.CachingQuickStart` and `Spring.MsmqQuickStart` need Windows and Visual Studio 2026. Most show [features that only .NET Framework has](../net-framework/index.md). [Caching](../aspects/caching.md) and [NHibernate](../data/nhibernate.md) also work on modern .NET; only the web pages of those two examples don't.
