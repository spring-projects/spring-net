---
title: Type converters and variable sources
description: The text that each type accepts in XML, and all sources of values for placeholders.
---

The container turns text into the type of a property with a type converter, and fills `${name}` from a variable source. [Convert values](../container/type-conversion.md) and [Read settings](../container/settings.md) show how to use them and how to write your own.

## Type converters

Spring.NET adds converters for these types:

| Type | Text |
|---|---|
| `Color` | `255,0,0`, or four numbers with the opacity first. Names such as `Red` on .NET Framework only |
| `FileInfo` | A path |
| `ICredentials`, `NetworkCredential` | `user:password` or `domain\user:password`. Each part can have only letters, digits, `_` and `.`: for other passwords, create a `NetworkCredential` with `<constructor-arg>` |
| `LogLevel` | `Information`, `Warning` and so on. Also `Info`, `Warn`, `Fatal`, `All`, `Off` |
| `NameValueCollection` | XML text with `<add key="…" value="…"/>`. Use [`<name-values>`](xml-objects.md#values) |
| `Regex` | A regular expression |
| `RegistryKey` | `HKEY_CURRENT_USER\Software\Shop`. Windows only. The key must exist, and is opened for writing: most keys of `HKEY_LOCAL_MACHINE` need administrator rights |
| `ResourceManager` | `Shop.Texts, Shop`: the resource and its assembly |
| `Stream` | The address of a [resource](../container/resources.md) |
| `String[]` and other arrays | `a,b`. A space after the comma stays in the text |
| `TimeSpan` | `100ms`, `30s`, `5m`, `1h`, `2d` or `00:05:00`. A number alone means days |
| `Type` | `Shop.Order, Shop` |
| `Uri` | An absolute address |

- An enum accepts its names, in any case. `A,B` combines flags.
- All other types use the converter that .NET knows for them: numbers, `bool`, `Guid`, `DateTime`, nullable types and every class with a `[TypeConverter]`. A property of the type [`IResource`](../container/resources.md) accepts an address in this way.
- A converter that you register replaces the one in this table, except for arrays: in code, or in [`app.config`](xml-app-config.md).

## Variable sources

They are in `Spring.Objects.Factory.Config`, and belong into `VariableSource` or `VariableSources` of a `VariablePlaceholderConfigurer`:

| Class | Reads | Set |
|---|---|---|
| `CommandLineArgsVariableSource` | Arguments such as `/name:value` | `ArgumentPrefix`, `ValueSeparator` |
| `ConfigSectionVariableSource` | A section of `app.config` with `<add key="…" value="…"/>` | `SectionName` or `SectionNames` |
| `ConfigurableVariableSource` | Values in the XML file itself | `Variables`, with `<name-values>` |
| `ConnectionStringsVariableSource` | `<connectionStrings>`: `${shop.connectionString}`, `${shop.providerName}` | |
| `DictionaryVariableSource` | Values you add in code | `Add(name, value)` |
| `EnvironmentVariableSource` | Environment variables | |
| `PropertyFileVariableSource` | Files with `name=value` | `Location` or `Locations`, `IgnoreMissingResources` |
| `RegistryVariableSource` | The values of a registry key. Windows only | `Key` |
| `SpecialFolderVariableSource` | Folders of the system, such as `${ApplicationData}`: the names of [`Environment.SpecialFolder`](https://learn.microsoft.com/dotnet/api/system.environment.specialfolder) | |

The configurer has more properties:

| Property | Default | |
|---|---|---|
| `PlaceholderPrefix`, `PlaceholderSuffix` | `${` and `}` | |
| `IgnoreUnresolvablePlaceholders` | `false` | `true` leaves an unknown `${…}` in the text, and all that follow it in the same text. `false` stops the start |
| `IncludeAncestors` | `false` | Also changes the definitions of the parent containers |
| `Order` | The highest number | The lowest runs first, if there are several |

`PropertyPlaceholderConfigurer` replaces `${…}` too, from its `Properties` and `Locations`, and is the one that [`[Value]`](../container/settings.md) asks. `PropertyOverrideConfigurer` works without placeholders: the key `orderService.MaxLines` sets that property of that object. The files in `Locations` of these two are XML, not lines of `name=value`:

<!-- snippet: converters-overrides title="overrides.xml" -->
```xml title="overrides.xml"
<configuration>
  <spring-config>
    <add key="orderService.MaxLines" value="50" />
  </spring-config>
</configuration>
```
<!-- endsnippet -->
