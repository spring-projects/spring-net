---
title: Binding redirects on .NET Framework
description: Which redirects version 4 needs, who writes them, and how to find the missing one.
---

.NET Framework loads exactly the assembly version that a library was compiled against. When two libraries ask for different versions, `App.config` or `web.config` has to say which one to use. Modern .NET has no such redirects.

## Let the build write them

An executable or a test project in SDK style gets them by itself. In an older project file, turn it on:

```xml title="Shop.csproj"
<PropertyGroup>
  <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>
  <GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>
</PropertyGroup>
```

The result goes to `Shop.exe.config` in the output folder, not to your `App.config`.

A web application is the exception: the build does not write to `web.config`. Visual Studio warns about the conflicts and can add the redirects when you double-click the warning. The NuGet packages of MVC and Web API add their own.

## Assemblies that moved

| Assembly | With 3.1 | With 4.0 |
|---|---|---|
| `Spring.*` | 3.1.0.0 | 4.0.0.0 |
| `Microsoft.Bcl.HashCode` | 1.0.0.0 | 6.0.0.0 |
| `Microsoft.Extensions.Logging.Abstractions` | 8.0.0.0 | 8.0.0.3 |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 8.0.0.0 | 8.0.0.2 |
| `NHibernate` | 5.6.0.0 | 5.7.0.0 |
| `Quartz` | 3.12.0.0 | 3.22.9.0 |
| `System.Web.Mvc`, `System.Web.Http`, `System.Web.Http.WebHost` | 5.2.7.0 | 5.3.0.0 |
| `System.Net.Http.Formatting` | 5.2.7.0 | 6.0.0.0 |
| `Newtonsoft.Json`, through Web API | 6.0.0.0 | 13.0.0.0 |

## Write one by hand

```xml title="web.config"
<runtime>
  <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
    <dependentAssembly>
      <assemblyIdentity name="Spring.Core" publicKeyToken="65e474d141e25e07" culture="neutral" />
      <bindingRedirect oldVersion="0.0.0.0-4.0.0.0" newVersion="4.0.0.0" />
    </dependentAssembly>
  </assemblyBinding>
</runtime>
```

`newVersion` is the *assembly* version of the file in your `bin` folder. It is not always the package version:

```powershell
[Reflection.AssemblyName]::GetAssemblyName("$PWD\bin\Quartz.dll").FullName
```

:::caution[A redirect does not make old code fit]
A library compiled against Spring.NET 3 loads with a redirect to 4.0. It still fails when it uses something that 4.0 removed or changed. Recompile it, or update it.
:::

## Find the missing one

The exception is a `FileLoadException`, often inside a `TypeInitializationException`: "Could not load file or assembly '…, Version=…' or one of its dependencies. The located assembly's manifest definition does not match the assembly reference."

It names the assembly and the version that was asked for. Redirect that range to the version in your `bin` folder.
