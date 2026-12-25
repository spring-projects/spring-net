---
title: Turn on logging
description: Give Spring.NET a logger factory, and choose how much it writes.
---

Set `Spring.LogManager.LoggerFactory` before you create the first container. Until then, Spring.NET writes nothing:

<!-- snippet: logging-setup title="Program.cs" {6} -->
```csharp title="Program.cs" {6}
using var loggers = LoggerFactory.Create(logging => logging
    .AddConsole()
    .AddFilter("Spring", LogLevel.Information));

// Before the first container: the loggers it has made already stay as they are.
Spring.LogManager.LoggerFactory = loggers;
```
<!-- endsnippet -->

`AddConsole` is in the package `Microsoft.Extensions.Logging.Console`. Any other provider for `Microsoft.Extensions.Logging` works, too, such as Serilog or NLog.

In a [Generic Host](host.md), take the `ILoggerFactory` of the host.

:::caution[The order matters]
Many classes get their logger once per process. If you set the factory after the first container, they stay silent.
:::

## Choose the level

The category is the full name of the class, so a filter for `Spring` covers the whole container.

| Level | You see |
|---|---|
| `Warning` | What went wrong but did not stop the container, such as an event listener that failed |
| `Information` | One line when a container has started. With an [auto-proxy creator](../aspects/auto-proxy.md), also which advisors match and which objects get a proxy |
| `Debug` | Each object that is created, and why. Also [the values of settings](settings.md), passwords included |

`Debug` for `Spring.Objects.Factory` helps when the wrong object is injected.

To log the calls of *your* methods, use [an aspect](../aspects/logging-and-validation.md). For a change from Common.Logging, read [the upgrade page](../upgrade/logging.md).
