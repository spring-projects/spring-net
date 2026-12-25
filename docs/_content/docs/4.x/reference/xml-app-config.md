---
title: "XML: app.config sections"
description: The sections of Spring.NET in app.config or web.config, their elements, and what works on modern .NET.
---

Spring.NET reads six sections from the group `spring` of `app.config` or `web.config`, on .NET Framework and on modern .NET. Declare those that you use:

<!-- snippet: xml-app-config-file title="App.config" {4-9} -->
```xml title="App.config" {4-9}
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <section name="typeAliases" type="Spring.Context.Support.TypeAliasesSectionHandler, Spring.Core" />
      <section name="typeConverters" type="Spring.Context.Support.TypeConvertersSectionHandler, Spring.Core" />
      <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core" />
      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core" />
    </sectionGroup>
  </configSections>

  <spring>
    <typeAliases>
      <alias name="Weight" type="Shop.Configured.Sections.Weight, Shop" />
    </typeAliases>
    <typeConverters>
      <converter for="Weight" type="Shop.Configured.Sections.WeightConverter, Shop" />
    </typeConverters>
    <parsers>
      <parser type="Shop.CustomNamespaces.ShopNamespaceParser, Shop" />
    </parsers>
    <context name="shop">
      <resource uri="file://~/Reference/custom-namespaces.xml" />
      <context name="admin">
        <resource uri="file://~/Reference/admin.xml" />
      </context>
    </context>
  </spring>

</configuration>
```
<!-- endsnippet -->

A container of the section `context` is created by the first call that asks for it:

<!-- snippet: xml-app-config-contexts title="Program.cs" -->
```csharp title="Program.cs"
var shop = ContextRegistry.GetContext("shop");
var admin = ContextRegistry.GetContext("admin");
```
<!-- endsnippet -->

An unknown name throws an `ApplicationContextException`. `GetContext()` without a name returns the outer container.

## Sections

The handlers are in `Spring.Context.Support`, in the assembly `Spring.Core`.

| Section | Handler | Elements |
|---|---|---|
| `context` | `Spring.Context.Support.ContextHandler` | `<resource uri="…">` for each [file](../container/resources.md). `<context>` for a [child container](../container/index.md). Each needs at least one `<resource>` |
| `objects` | `Spring.Context.Support.DefaultSectionHandler` | [Object definitions](xml-objects.md) in the file itself. The `context` reads them with `<resource uri="config://spring/objects"/>` |
| `parsers` | `Spring.Context.Support.NamespaceParsersSectionHandler` | `<parser type="…">`: [your own namespaces](../container/custom-namespaces.md). The namespaces of Spring.NET need no entry |
| `resourceHandlers` | `Spring.Context.Support.ResourceHandlersSectionHandler` | `<handler protocol="db" type="…">`: a class for [addresses](../container/resources.md) such as `db://…` |
| `typeAliases` | `Spring.Context.Support.TypeAliasesSectionHandler` | `<alias name="…" type="…">`: short names for `type="…"` and [expressions](expression-language.md#types-and-new-objects) |
| `typeConverters` | `Spring.Context.Support.TypeConvertersSectionHandler` | `<converter for="…" type="…">`: a [type converter](converters-and-variables.md) |

A `<context>` has these attributes:

| Attribute | Default | Meaning |
|---|---|---|
| `name` | `spring.root` for the outer one | The name for `ContextRegistry.GetContext("…")` |
| `type` | `XmlApplicationContext` | The class of the container |
| `caseSensitive` | `true` | `false` ignores the case of object names |

- In a web application, the handler is `Spring.Context.Support.WebContextHandler, Spring.Web`, or `MvcContextHandler` of `Spring.Web.Mvc5`. With both, the defaults are `WebApplicationContext` and `caseSensitive="false"`, and a `<context>` inside another one stops the start.
- `Spring.Objects.Factory.Xml.ObjectFactorySectionHandler` makes an object factory of a section of your own. It is rarely useful.

## On modern .NET

- The file is `Shop.dll.config` beside the program, not `Shop.exe.config`. The build makes it from `App.config`.
- The packages of Spring.NET bring `System.Configuration.ConfigurationManager`, so your project needs nothing more.
- `web.config` isn't read.
- Sections of your own keep working, also with the handler `System.Configuration.NameValueSectionHandler, System, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089`.

[Move to modern .NET](../upgrade/to-modern-dotnet.md) has a complete file with settings. To use `appsettings.json`, put the container into the [Generic Host](../container/host.md).
