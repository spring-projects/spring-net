---
title: Move from .NET Framework to modern .NET
description: The order of work, what you can keep as it is, and what does not come along.
---

Your configuration is what makes this move easier than most. The XML files, the `App.config` sections and `ContextRegistry` work on modern .NET as they are.

This page is about services, console applications, desktop applications and libraries. For Web Forms and MVC 5, read [Move a Web Forms or MVC 5 application](web-applications.md) first.

## The order of work

1. **Upgrade to 4.0 on .NET Framework**, and release that. See [Upgrade from 3.x to 4.0](3-to-4.md). When something breaks later, you know that it is .NET and not Spring.NET.
2. **Remove what will not come along.** See the table below.
3. **Convert the projects to SDK style**, still on .NET Framework.
4. **Build libraries for both**, and run their tests on both.
5. **Switch the application**, and change the few configuration values that [differ](what-differs.md).
6. **Put the container into the Generic Host**, if you want what it offers. It is optional.

Microsoft's [porting guide](https://learn.microsoft.com/dotnet/core/porting/) covers everything around Spring.NET.

## What stays the same

| | On modern .NET |
|---|---|
| XML object definitions and all namespaces of version 4 | Same |
| `App.config` with `spring/context`, `spring/objects` and `spring/typeAliases` | Same |
| `ContextRegistry.GetContext()` | Same |
| `[Configuration]` classes and scanning | Same |
| Expressions, validation, aspects | Same |
| `AdoTemplate`, `[Transaction]`, NHibernate 5 | Same; some [provider names](what-differs.md#database-providers) change |
| NMS and Quartz3 | Same, but a message in a transaction [waits for the commit](what-differs.md#ambient-state) |

## What does not come along

| | Do this |
|---|---|
| `Spring.Web`, `Spring.Web.Mvc5`, conversations | A new web layer: [Move a Web Forms or MVC 5 application](web-applications.md) |
| MSMQ | Move to another broker, or keep that part on .NET Framework: [MSMQ](what-differs.md#msmq) |
| Transactions over several databases | Avoid them, or turn them on, on Windows only: [Distributed transactions](../data/transaction-managers.md#distributed-transactions) |
| `ServiceDomainPlatformTransactionManager` | `TxScopeTransactionManager` |
| `web://` in resource names | `file://~/` or `assembly://` |

## Build for both

Let a library have both targets for a while. You move one project at a time, and the application on .NET Framework keeps working:

```xml title="Shop.Services.csproj"
<PropertyGroup>
  <TargetFrameworks>net472;net10.0</TargetFrameworks>
</PropertyGroup>
```

Do the same with its test project. `Spring.Testing.NUnit` and `Spring.Testing.Microsoft` support both.

## Keep App.config

This file is from an application of 3.x, and runs on .NET 10 without a change:

<!-- snippet: app-config title="App.config" {5-7,24-26} -->
```xml title="App.config" {5-7,24-26}
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core" />
      <section name="objects" type="Spring.Context.Support.DefaultSectionHandler, Spring.Core" />
      <section name="typeAliases" type="Spring.Context.Support.TypeAliasesSectionHandler, Spring.Core" />
    </sectionGroup>
  </configSections>

  <appSettings>
    <add key="greeting" value="Hello from" />
  </appSettings>

  <connectionStrings>
    <add name="shop" connectionString="Data Source=shop.db" providerName="System.Data.SQLite" />
  </connectionStrings>

  <spring>
    <typeAliases>
      <alias name="Greeter" type="Shop.Configured.Greeter, Shop" />
    </typeAliases>

    <context>
      <resource uri="config://spring/objects" />
    </context>

    <objects xmlns="http://www.springframework.net">
      <object type="Spring.Objects.Factory.Config.VariablePlaceholderConfigurer, Spring.Core">
        <property name="VariableSources">
          <list>
            <object type="Spring.Objects.Factory.Config.ConfigSectionVariableSource, Spring.Core">
              <property name="SectionName" value="appSettings" />
            </object>
            <object type="Spring.Objects.Factory.Config.ConnectionStringsVariableSource, Spring.Core" />
          </list>
        </property>
      </object>

      <object id="greeter" type="Greeter">
        <constructor-arg name="greeting" value="${greeting} ${shop.connectionString}" />
      </object>
    </objects>
  </spring>

</configuration>
```
<!-- endsnippet -->

The container starts from it as before:

<!-- snippet: app-config-context title="Program.cs" -->
```csharp title="Program.cs"
IApplicationContext context = ContextRegistry.GetContext();
```
<!-- endsnippet -->

The build copies the file to `Shop.dll.config` beside the program. On .NET Framework, it was `Shop.exe.config`. A deployment that replaces this file has to use the new name.

New settings can go to `appsettings.json`. Spring.NET does not read that file. Pass the values into the container, as in the [Generic Host](../container/host.md).

## Put the container into the Generic Host

The Generic Host runs worker services, Windows services and ASP.NET Core. Register the container as a service of the host, and each side can use objects of the other: [Use Spring.NET with the .NET Generic Host](../container/host.md) has the code. It needs no package, and works on .NET Framework too, so you can do it before the switch or after it.

## Check before you switch

- The container starts with the real configuration, in a test, on both targets.
- No `type="…"` names an assembly that is gone, such as `System.Web` or `System.Messaging`.
- Text that depends on the culture looks right. Modern .NET takes its culture data from ICU, and some date and number formats differ.
- No [`async` method has `[Transaction]`](../aspects/async.md).
