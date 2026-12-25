---
title: Read settings
description: Pass values from appsettings.json, environment variables, App.config or a file to your objects.
---

In code, a configuration class reads settings from `IConfiguration`. In XML, `${name}` stands for a setting, and the container puts the value in when it starts.

::::tabs[Configuration]

:::tab[Code]

Spring.NET does not read `appsettings.json`. Load it with `Microsoft.Extensions.Configuration`, and give the result to the container before `Refresh()`:

<!-- snippet: settings-program title="Program.cs" {8} -->
```csharp title="Program.cs" {8}
IConfiguration settings = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .AddEnvironmentVariables()
    .Build();

using var context = new CodeConfigApplicationContext();
context.ObjectFactory.RegisterSingleton("settings", settings);
context.ScanWithTypeFilter(type => type == typeof(MailConfiguration));
context.Refresh();
```
<!-- endsnippet -->

A configuration class can then ask for it:

<!-- snippet: settings-code title="MailConfiguration.cs" {4-5,9} -->
```csharp title="MailConfiguration.cs" {4-5,9}
[Configuration]
public class MailConfiguration
{
    [Autowired]
    public IConfiguration Settings { get; set; }

    [ObjectDef]
    public virtual Mailer Mailer()
        => new Mailer(Settings["MailServer"], Settings.GetValue<int>("MailRetries"));
}
```
<!-- endsnippet -->

The package `Microsoft.Extensions.Hosting` brings everything this needs. In a [Generic Host](host.md), the host has loaded the settings already.

:::

:::tab[XML]

A [`VariablePlaceholderConfigurer`](api:Spring.Objects.Factory.Config.VariablePlaceholderConfigurer) replaces `${…}`. It asks its sources in their order, and the first that knows the name wins. Here, an environment variable wins over the file:

<!-- snippet: settings-xml title="objects.xml" {6-9,15-16} -->
```xml title="objects.xml" {6-9,15-16}
<objects xmlns="http://www.springframework.net">

  <object type="Spring.Objects.Factory.Config.VariablePlaceholderConfigurer, Spring.Core">
    <property name="VariableSources">
      <list>
        <object type="Spring.Objects.Factory.Config.EnvironmentVariableSource, Spring.Core" />
        <object type="Spring.Objects.Factory.Config.PropertyFileVariableSource, Spring.Core">
          <property name="Location" value="file://~/settings.properties" />
        </object>
      </list>
    </property>
  </object>

  <object id="mailer" type="Shop.Settings.Mailer, Shop">
    <constructor-arg name="server" value="${MailServer}" />
    <constructor-arg name="retries" value="${MailRetries}" />
  </object>

</objects>
```
<!-- endsnippet -->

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

[Converters and variable sources](../../3.x/object-wrapper-and-type-conversion.md) lists the others, and [Keep App.config](../upgrade/to-modern-dotnet.md#keep-appconfig) shows two of them.

For `appsettings.json`, write a source, and put it into the list as `<object type="Shop.Settings.AppSettingsVariableSource, Shop" />`:

<!-- snippet: settings-json-source title="AppSettingsVariableSource.cs" -->
```csharp title="AppSettingsVariableSource.cs"
public class AppSettingsVariableSource : IVariableSource
{
    private readonly IConfiguration _settings = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json")
        .Build();

    public bool CanResolveVariable(string name) => _settings[name] != null;

    public string ResolveVariable(string name) => _settings[name];
}
```
<!-- endsnippet -->

## When a value is missing

In XML, the container does not start. It throws an `ObjectDefinitionStoreException` with the text `Could not resolve placeholder 'MailServer'`. There is no notation for a default value: add a source with the defaults at the end of the list.

In code, `Settings["MailServer"]` is `null`. Check what you cannot do without.

## Use a setting in an attribute

`[Value("${Currency}")]` sets a property of an object that is found [by scanning](scanning.md). It needs a `PropertyPlaceholderConfigurer`:

<!-- snippet: settings-value title="SettingsConfiguration.cs" {5,15} -->
```csharp title="SettingsConfiguration.cs" {5,15}
[Configuration]
public class SettingsConfiguration
{
    [ObjectDef]
    public virtual PropertyPlaceholderConfigurer Settings() => new()
    {
        Properties = new() { ["Currency"] = "EUR" },
        EnvironmentVariableMode = EnvironmentVariableMode.Override
    };
}

[Component]
public class PriceFormatter
{
    [Value("${Currency}")]
    public string Currency { get; set; }
}
```
<!-- endsnippet -->

`Properties` holds the defaults. With `Override`, an environment variable of the same name wins.

- Have one `PropertyPlaceholderConfigurer` only. With two, it is chance which one `[Value]` asks.
- A `VariablePlaceholderConfigurer` does not work with `[Value]`: the start fails.
- A `[Value]` in the class that creates the configurer stays `null`, without an error.

:::caution[Passwords in the log]
At the level `Debug`, both configurers log every value they put in. Keep the category `Spring.Objects.Factory.Config` at `Information` when settings are secret.
:::
