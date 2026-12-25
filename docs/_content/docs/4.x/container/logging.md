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

Two kinds of application have a place for it:

- In a [Generic Host](host.md), take the `ILoggerFactory` of the host.
- In a web application on .NET Framework, set it in the static constructor of the class in `Global.asax.cs`. That always runs before the container starts.

:::caution[Order and lifetime]
- Many classes get their logger once per process. If you set the factory after the first container, they stay silent.
- Don't dispose the factory while a container can still be created. A container that is made after that fails with an `ObjectDisposedException`. A host disposes its factory at the end, so in tests that build several hosts, set `LogManager.LoggerFactory` to `null` after each.
:::

## Choose the level

The category is the full name of the class, so a filter for `Spring` covers the whole container. Two aspects write elsewhere, and need a filter of their own:

- The `log` rules of [`ExceptionHandlerAdvice`](../aspects/retry-and-exceptions.md#translate-exceptions) use the category `LogExceptionHandler`, or the one you set as `LogName`. Their level is `Trace`, unless you set `LogLevel`.
- [`SimpleLoggingAdvice`](../aspects/logging-and-validation.md) with `useDynamicLogger` uses the class of your object.

| Level | You see |
|---|---|
| `Warning` | What went wrong but did not stop the container, such as an event listener that failed |
| `Information` | One line when a container has started. With an [auto-proxy creator](../aspects/auto-proxy.md), also which advisors match and which objects get a proxy |
| `Debug` | Each object that is created, and why. Also the names of the [settings](settings.md) that are put in, not their values |

`Debug` for `Spring.Objects.Factory` helps when the wrong object is injected.

The error for a value that can't be converted to the type of its property does contain the value, in the log and in the exception.

To log the calls of *your* methods, use [an aspect](../aspects/logging-and-validation.md). For a change from Common.Logging, read [the upgrade page](../upgrade/logging.md).
