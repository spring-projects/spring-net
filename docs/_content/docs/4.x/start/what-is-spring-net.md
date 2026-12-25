---
title: What Spring.NET is
description: A container and a set of libraries for .NET, in maintenance, and where they run.
---

Spring.NET is a container for .NET, with libraries built on it. The container creates the objects of an application and gives each one what it needs. The libraries use the same objects for transactions, data access, messaging, scheduling and tests.

It began as a port of the Java Spring Framework; version 1.0 came out in 2005. The ideas are the same, and the code is its own.

## What is in it

| Part | What it does |
|---|---|
| Container | Creates and connects objects described in C#, in attributes or in XML |
| Expressions and validation | Read values of objects, and check them, from configuration |
| Aspects | Run your code before, after or around method calls |
| Transactions | Declare transactions with an attribute, for ADO.NET and NHibernate |
| Data access | Run SQL without opening, closing and disposing by hand |
| Messaging and scheduling | Send and receive messages with NMS, run jobs with Quartz.NET |
| Tests | Load the container in NUnit and MSTest, and roll back the database |
| Web | Web Forms, MVC 5 and Web API 2 on .NET Framework |

The parts come in several packages, so you install only [what you need](packages.md).

## Its status

Spring.NET is in maintenance: it gets fixes, security updates and support for new .NET versions. New features are rare. Its community maintains it; the Spring team does not.

Version 3 is the current release. Version 4 adds builds for .NET 10 and drops packages for technologies that .NET itself has left behind. [Upgrade from 3.x to 4.0](../upgrade/3-to-4.md) lists what changed.

## Where it runs

- **.NET 10** has builds of its own, except for the web packages. .NET 11 uses them too.
- **.NET 8 and 9** use the .NET Standard 2.0 builds. NUnit support, Quartz4 and the web packages have none.
- **.NET Framework** 4.7.2 or later runs every package except Quartz4.

It runs on Windows, Linux and macOS. The web packages and MSMQ need Windows.

## Get help

Ask in the [discussions](https://github.com/spring-projects/spring-net/discussions). Report faults in the [issues](https://github.com/spring-projects/spring-net/issues). The [license](https://github.com/spring-projects/spring-net/blob/main/license.txt) is Apache 2.0.

Next: [When to use Spring.NET, and when not](when-to-use.md), or go straight to the [quick start](quick-start.md).
