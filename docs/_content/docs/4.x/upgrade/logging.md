---
title: Move from Common.Logging to Microsoft.Extensions.Logging
description: Give Spring.NET a logger factory, and remove what configured Common.Logging.
---

Since 3.0.3, Spring.NET logs through `Microsoft.Extensions.Logging`. It no longer reads the `common/logging` section, and is silent until you give it a logger factory.

## Give it a factory

Set `Spring.LogManager.LoggerFactory` once, before the first container is created. [Turn on logging](../container/logging.md) has the code, the place for it in a host or a web application, and the categories to filter.

Serilog, NLog, log4net and others have a provider for `Microsoft.Extensions.Logging`, so your log files stay as they are.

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

Messages are templates with named values, such as `Creating instance of Object '{ObjectName}'`, so a structured log can search by object name. Since 3.1, `Spring.Data` no longer writes connection strings to the log. For a value that comes from `${…}`, the `Debug` log has the name of the placeholder only: see [Read settings](../container/settings.md). The error for a value that can't be converted contains the value.
