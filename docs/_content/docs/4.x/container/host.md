---
title: Use Spring.NET with the .NET Generic Host
description: Run a Spring.NET container inside a worker service or ASP.NET Core, and share objects in both directions.
---

Register the Spring.NET container as a service of the host. Then each side can use objects of the other. No extra package is needed, and it works on .NET Framework, too.

## Start the container

This method creates the container. The host calls it once:

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/HostContainerTests.cs#host-start{4,7,9}[ShopContainer.cs]

`RegisterSingleton` gives a service of the host to Spring.NET. It must come before `Refresh()`. A configuration class asks for the service by its type:

<<< @/test/Spring/Spring.Documentation.Tests/Container/HostContainerTests.cs#host-objects{5-6}[ShopConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/HostContainerTests.cs#host-start-xml{4,7-8}[ShopContainer.cs]

`RegisterSingleton` gives a service of the host to Spring.NET, under a name. It must come before `Refresh()`. A definition refers to that name:

<<< @/test/Spring/Spring.Documentation.Tests/Container/host.xml#host-xml{2}[Container/host.xml]

:::

::::

## Register it in the host

<<< @/test/Spring/Spring.Documentation.Tests/Container/HostContainerTests.cs#host-program{4,7-8}[Program.cs]

Each object that the host needs gets such a registration. The services of the host then ask for it in their constructors, and know nothing of Spring.NET:

<<< @/test/Spring/Spring.Documentation.Tests/Container/HostContainerTests.cs#host-worker{1}[PriceWorker.cs]

## In ASP.NET Core

Use the same two registrations with the builder of ASP.NET Core. Controllers and endpoints get the objects:

```csharp title="Program.cs"
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(ShopContainer.Start);
builder.Services.AddSingleton(services =>
    services.GetRequiredService<IApplicationContext>().GetObject<IPricing>());

var app = builder.Build();
app.Services.GetRequiredService<IApplicationContext>(); // start it now
app.MapGet("/prices/{product}", (string product, IPricing pricing) => pricing.Price(product));
app.Run();
```

The scopes `request` and `session` of Spring.NET belong to [ASP.NET on .NET Framework](../net-framework/web-scopes.md), and do not exist here.

## Start and end

- The container starts when something first asks for it. Until then, a mistake in its configuration stays hidden, and its listeners and schedulers do nothing. Ask for `IApplicationContext` before `Run()`, as above.
- The host disposes the container at the end.
- Both sides dispose an object that they share. Its `Dispose` must allow a second call.
- In tests that build several hosts, set `Spring.LogManager.LoggerFactory` to `null` after each. It belongs to the host, and is gone with it.

:::caution[Share singletons only]
Do not give a *scoped* service, such as a `DbContext`, to the container. It would live as long as the application, and be used by several threads at once.
:::
