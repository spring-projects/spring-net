---
title: Choose your upgrade path
description: Which version and which .NET to go to, and in which order.
---

Move one step at a time, and keep the application running after each one. The version of Spring.NET and the version of .NET are separate steps.

```mermaid title="One step at a time"
flowchart LR
  accDescr: From 2.x or older to 3.1, then to 4.0 on .NET Framework, then to modern .NET.
  A[2.x or older] --> B[3.1]
  B --> C[4.0 on<br/>.NET Framework 4.7.2]
  C --> D[4.0 on<br/>modern .NET]
```

You can stop at any of them.

## Find your row

| Your application | Do this |
|---|---|
| Runs on 2.x or older | [Upgrade to 3.1](2-and-older.md) first |
| Runs on 3.x and uses a package that 4.0 removed | [Replace the package](removed-packages.md) while still on 3.1, or stay there |
| Runs on 3.x, and stays on .NET Framework | [Upgrade to 4.0](3-to-4.md), then check the [binding redirects](binding-redirects.md) |
| Shall leave .NET Framework | Upgrade to 4.0 first, then [move to modern .NET](to-modern-dotnet.md) |
| Is a Web Forms or MVC 5 application | It can use 4.0 on .NET Framework; [moving further](web-applications.md) means a new web layer |
| Runs on .NET 8 or 9 with 3.x | [Upgrade to 4.0](3-to-4.md); you get the .NET Standard 2.0 builds, as before |

## Stay on 3.1

That is a valid choice for an application that is itself near its end, or that depends on .NET Remoting or WCF exporters. It keeps working. Use 3.1.1 or later: 3.1.0 brings packages with known vulnerabilities into your application. The [3.x manual](../../3.x/index.md) stays online.

Fixes and security updates go to version 4.

## Before you start

- Have tests that start the container. Most mistakes of an upgrade show when it is created.
- Turn on [logging](logging.md). Spring.NET is silent without it.
- Look for `async` methods with `[Transaction]`. In 3.x, their transaction ended too early without an error. In 4.0, [the transaction waits for their work with `TxScopeTransactionManager`, and otherwise the call throws](../aspects/async.md#transactions).
