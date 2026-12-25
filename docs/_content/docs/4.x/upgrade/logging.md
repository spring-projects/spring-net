---
title: Move from Common.Logging to Microsoft.Extensions.Logging
description: Give Spring.NET a logger factory, and remove what configured Common.Logging.
---

Since 3.0.3, Spring.NET logs through `Microsoft.Extensions.Logging`. It no longer reads the `common/logging` section, and is silent until you give it a logger factory.

## Give it a factory

Do this once, before the first container is created:

<!-- snippet: logging-setup title="Program.cs" -->
```csharp title="Program.cs"
using var loggers = LoggerFactory.Create(logging => logging
    .AddConsole()
    .AddFilter("Spring", LogLevel.Information));

// Before the first container: the loggers it has made already stay as they are.
Spring.LogManager.LoggerFactory = loggers;
```
<!-- endsnippet -->

`AddConsole` is in the package `Microsoft.Extensions.Logging.Console`. Serilog, NLog, log4net and others have a provider for `Microsoft.Extensions.Logging`, so your log files stay as they are.

The category of a message is the full name of the class that writes it, so `AddFilter("Spring", …)` covers them. `LogExceptionHandler`, and the `log` statements of `ExceptionHandlerAdvice` with it, are the exception: they write to the category `LogExceptionHandler`, or the one you set as `LogName`, at the level `Trace` unless you set `LogLevel`. Give that category a filter of its own.

:::caution[Order and lifetime]
- A logger that was created before the factory was set stays silent.
- Do not dispose the factory while a container can still be created. In a Generic Host, the host owns the factory and disposes it at the end. A container made after that fails with an `ObjectDisposedException`. In tests, set `LogManager.LoggerFactory` back to `null`.
:::

In a web application on .NET Framework, set it in the static constructor of the class in `Global.asax.cs`. That runs before `Spring.Web` creates the container.

## Remove the old configuration

From `App.config` or `web.config`:

```xml title="App.config" del={2-4,8-14}
<configSections>
  <sectionGroup name="common">
    <section name="logging" type="Common.Logging.ConfigurationSectionHandler, Common.Logging" />
  </sectionGroup>
  <!-- the sections of Spring.NET stay -->
</configSections>

<common>
  <logging>
    <factoryAdapter type="Common.Logging.Simple.ConsoleOutLoggerFactoryAdapter, Common.Logging">
      <arg key="level" value="INFO" />
    </factoryAdapter>
  </logging>
</common>
```

Then remove the `Common.Logging` packages, unless your own code uses them. Both can run side by side.

## Correct expressions that log

`LogExceptionHandler` used to accept a call on `#log`. It takes the message only now, and has a property for the level:

<!-- snippet: exception-log title="objects.xml" -->
```xml title="objects.xml"
<object type="Spring.Aspects.Exceptions.LogExceptionHandler, Spring.Aop">
  <property name="ConstraintExpressionText" value="#e is T(System.IO.IOException)" />
  <property name="ActionExpressionText" value="'Could not save ' + #args[0] + ': ' + #e.Message" />
  <property name="LogLevel" value="Critical" />
</object>
```
<!-- endsnippet -->

`#log.Fatal('…', #e)` writes nothing any more, except a warning that names this change.

## What the messages look like

Messages are templates with named values, such as `Creating instance of Object '{ObjectName}'`, so a structured log can search by object name. Since 3.1, `Spring.Data` no longer writes connection strings to the log. Values that come from `${…}` are still written at the level `Debug`: see [Read settings](../container/settings.md).
