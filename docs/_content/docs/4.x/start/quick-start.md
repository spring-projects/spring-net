---
title: Quick start
description: Create a console application whose objects are created and connected by Spring.NET.
---

You need the .NET 10 SDK. This page builds a console application with two classes, and lets Spring.NET connect them. It also works with the packages of version 3.1, with the change below.

## Create the project

The name matters, because the XML below names the assembly:

```sh
dotnet new console -n Shop
cd Shop
dotnet add package Spring.Core
```

:::caution[Until version 4 is released, this installs 3.1]
Version 3.1 has no `context.Register`. If you configure in code, write this line in its place:

```csharp
context.ScanWithTypeFilter(type => type == typeof(ShopConfiguration));
```
:::

## Write the classes

`OrderService` needs a repository. It asks for one in its constructor:

<<< @/test/Spring/Spring.Documentation.Tests/Start/Orders.cs#quick-start-classes{14}[Orders.cs]

## Describe and start

Choose C# or XML. Both give the same objects.

::::tabs[Configuration]

:::tab[Code]

A class with `[Configuration]` has one method for each object:

<<< @/test/Spring/Spring.Documentation.Tests/Start/ShopConfiguration.cs#quick-start-configuration[ShopConfiguration.cs]

The methods are `virtual` so that the container can override them: a second call of `OrderRepository()` returns the object that the first one made.

Start the container with that class, and ask for the service:

<<< @/test/Spring/Spring.Documentation.Tests/Start/QuickStartTests.cs#quick-start-usings+quick-start-program[Program.cs]

`Refresh()` starts the container, once. Add every configuration class before it: one that comes later is ignored without an error.

:::

:::tab[XML]

Each `<object>` has a name, and the type with its assembly:

<<< @/test/Spring/Spring.Documentation.Tests/objects.xml#quick-start-xml[objects.xml]

Have the build copy the file beside the program:

```xml title="Shop.csproj"
<ItemGroup>
  <None Update="objects.xml" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

Start the container with that file, and ask for the service. `~` is the folder of the program:

<<< @/test/Spring/Spring.Documentation.Tests/Start/QuickStartTests.cs#quick-start-usings+quick-start-program-xml[Program.cs]

:::

::::

## Run it

```sh
dotnet run
```

```text
Open orders: books, coffee
```

The container created `InMemoryOrderRepository`, passed it to the constructor of `OrderService`, and keeps both until it is disposed.

## See what the container does

Spring.NET is silent until you give it a logger factory. Add the package `Microsoft.Extensions.Logging.Console`, and write this as the first statement:

```csharp title="Program.cs"
Spring.LogManager.LoggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
```

It needs `using Microsoft.Extensions.Logging;`.

## Next

- [Container, objects and definitions](concepts.md) explains the words.
- [Code, attributes or XML](code-or-xml.md) helps you choose.
- [Choose the packages](packages.md) for transactions, databases and the rest.
