---
title: Read settings
description: Pass values from appsettings.json, environment variables, App.config or a file to your objects.
---

In code, a configuration class reads settings from `IConfiguration`. In XML, `${name}` stands for a setting, and the container puts the value in when it starts.

::::tabs[Configuration]

:::tab[Code]

Spring.NET does not read `appsettings.json`. Load it with `Microsoft.Extensions.Configuration`, and give the result to the container before `Refresh()`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/SettingsTests.cs#settings-program{8}[Program.cs]

A configuration class can then ask for it:

<<< @/test/Spring/Spring.Documentation.Tests/Container/SettingsTests.cs#settings-code{4-5,9}[MailConfiguration.cs]

The package `Microsoft.Extensions.Hosting` brings everything this needs. In a [Generic Host](host.md), the host has loaded the settings already.

:::

:::tab[XML]

A [`VariablePlaceholderConfigurer`](api:Spring.Objects.Factory.Config.VariablePlaceholderConfigurer) replaces `${…}`. It asks its sources in their order, and the first that knows the name wins. Here, an environment variable wins over the file:

<<< @/test/Spring/Spring.Documentation.Tests/Container/settings.xml#settings-xml{6-9,15-16}[objects.xml]

```properties title="settings.properties"
# The mail server of the shop
MailServer=mail.shop.example
MailRetries=3
```

A backslash starts an escape in this file, so write a path as `C:/temp` or `C:\\temp`.

`${…}` can be a part of a longer text. It also works in type names and in the name of a `ref`.

:::

::::

Have the build copy `appsettings.json` or `settings.properties` beside the program, as [the quick start](../start/quick-start.md) does with `objects.xml`.

## Choose the sources for XML

| Class in `Spring.Objects.Factory.Config` | Reads |
|---|---|
| `EnvironmentVariableSource` | Environment variables |
| `PropertyFileVariableSource` | A file with lines of `name=value` |
| `ConfigSectionVariableSource` | A section of `App.config`, such as `appSettings` |
| `ConnectionStringsVariableSource` | `${shop.connectionString}` and `${shop.providerName}` from `App.config` |
| `CommandLineArgsVariableSource` | Arguments such as `/MailRetries:5` |

[Converters and variable sources](../reference/converters-and-variables.md) lists the others, and [Keep App.config](../upgrade/to-modern-dotnet.md#keep-appconfig) shows two of them.

For `appsettings.json`, write a source, and put it into the list as `<object type="Shop.Settings.AppSettingsVariableSource, Shop" />`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/SettingsTests.cs#settings-json-source[AppSettingsVariableSource.cs]

## When a value is missing

In XML, the container does not start. It throws an `ObjectDefinitionStoreException` with the text `Could not resolve placeholder 'MailServer'`. There is no notation for a default value: add a source with the defaults at the end of the list.

In code, `Settings["MailServer"]` is `null`. Check what you cannot do without.

## Use a setting in an attribute

`[Value("${Currency}")]` sets a property of an object that is found [by scanning](scanning.md). It needs a `PropertyPlaceholderConfigurer`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/SettingsTests.cs#settings-value{5,15}[SettingsConfiguration.cs]

`Properties` holds the defaults. With `Override`, an environment variable of the same name wins.

- Have one `PropertyPlaceholderConfigurer` only. With two, it is chance which one `[Value]` asks.
- A `VariablePlaceholderConfigurer` does not work with `[Value]`: the start fails.
- A `[Value]` in the class that creates the configurer stays `null`, without an error.
