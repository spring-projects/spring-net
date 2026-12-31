---
title: When to use Spring.NET, and when not
description: Compare Spring.NET with the container that .NET has, and decide by what your application needs.
---

.NET has a container of its own, `Microsoft.Extensions.DependencyInjection`. For a new application that needs only dependency injection, use that one. It is part of ASP.NET Core and the Generic Host, and every .NET developer knows it.

Spring.NET is worth it when you need what it has beside the container.

## Decide

| Your situation | Use |
|---|---|
| A new application that needs only injection | The container of .NET |
| An application that runs on Spring.NET today | Keep it, and [upgrade](../upgrade/index.md) |
| The same configuration on .NET Framework and on modern .NET | Spring.NET |
| Objects described in XML that can change without a build | Spring.NET |
| Transactions or other behaviour declared by attribute, on plain classes | Spring.NET |
| NHibernate or ADO.NET with declared transactions | Spring.NET |
| Database code that is `async` from end to end | Not Spring.NET: `AdoTemplate` has no async methods, and its transaction aspect [waits for them](../aspects/async.md#transactions) only with `System.Transactions` |
| Native AOT or trimming | Not Spring.NET: it creates types and proxies at run time |

## What each one has

| | Container of .NET | Spring.NET |
|---|---|---|
| Constructor injection | Yes | Yes |
| Property injection | No | Yes |
| Description of objects | C# | C#, attributes, XML |
| Lifetimes | Singleton, scoped, transient | Singleton, prototype; request, session and application in ASP.NET on .NET Framework |
| Proxies and aspects | No | Yes |
| Declared transactions | No | Yes |
| Expressions in configuration | No | Yes |
| Scope per request in ASP.NET Core | Yes | No |
| Development | Active | Maintenance |

## Use both

They work side by side. In ASP.NET Core or a worker service, let the container of .NET run the application, and register the objects of Spring.NET that it needs. That takes about ten lines, and no extra package: see [Use Spring.NET with the .NET Generic Host](../container/host.md).

This is also a way to leave Spring.NET step by step: move one object at a time from its configuration to the other.

## What maintenance means for you

An application on Spring.NET can stay on it. Faults and vulnerabilities are fixed, and new .NET versions are supported. Do not expect new integrations. If your plan needs one that is not there, such as Entity Framework Core transactions, choose something else for that part.
