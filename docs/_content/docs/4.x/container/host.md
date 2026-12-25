---
title: Use Spring.NET with the .NET Generic Host
description: Run a Spring.NET container inside a worker service or ASP.NET Core, and share objects in both directions.
---

Register the Spring.NET container as a service of the host. Then each side can use objects of the other. No extra package is needed, and it works on .NET Framework, too.

## Start the container

This method creates the container. The host calls it once:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: host-start title="ShopContainer.cs" {4,7,9} -->
```csharp title="ShopContainer.cs" {4,7,9}
public static IApplicationContext Start(IServiceProvider services)
{
    // Before the first container.
    Spring.LogManager.LoggerFactory = services.GetRequiredService<ILoggerFactory>();

    var context = new CodeConfigApplicationContext();
    context.ObjectFactory.RegisterSingleton("settings", services.GetRequiredService<IConfiguration>());
    context.ScanWithTypeFilter(type => type == typeof(ShopConfiguration));
    context.Refresh();
    return context;
}
```
<!-- endsnippet -->

`RegisterSingleton` gives a service of the host to Spring.NET. It must come before `Refresh()`. A configuration class asks for the service by its type:

<!-- snippet: host-objects title="ShopConfiguration.cs" {5-6} -->
```csharp title="ShopConfiguration.cs" {5-6}
[Configuration]
public class ShopConfiguration
{
    // A service of the host.
    [Autowired]
    public IConfiguration Settings { get; set; }

    [ObjectDef]
    public virtual IPricing Pricing() => new Pricing(Settings);
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: host-start-xml title="ShopContainer.cs" {4,7-8} -->
```csharp title="ShopContainer.cs" {4,7-8}
public static IApplicationContext Start(IServiceProvider services)
{
    // Before the first container.
    Spring.LogManager.LoggerFactory = services.GetRequiredService<ILoggerFactory>();

    var context = new GenericApplicationContext();
    context.ObjectFactory.RegisterSingleton("settings", services.GetRequiredService<IConfiguration>());
    new XmlObjectDefinitionReader(context).LoadObjectDefinitions("file://~/Container/host.xml");
    context.Refresh();
    return context;
}
```
<!-- endsnippet -->

`RegisterSingleton` gives a service of the host to Spring.NET, under a name. It must come before `Refresh()`. A definition refers to that name:

<!-- snippet: host-xml title="Container/host.xml" {2} -->
```xml title="Container/host.xml" {2}
<object id="pricing" type="Shop.Hosted.Pricing, Shop">
  <constructor-arg ref="settings" />
</object>
```
<!-- endsnippet -->

:::

::::

## Register it in the host

<!-- snippet: host-program title="Program.cs" {4,7-8} -->
```csharp title="Program.cs" {4,7-8}
var builder = Host.CreateApplicationBuilder(args);

// The container is a service of the host.
builder.Services.AddSingleton(ShopContainer.Start);

// An object of the container becomes a service, too.
builder.Services.AddSingleton(services =>
    services.GetRequiredService<IApplicationContext>().GetObject<IPricing>());

builder.Services.AddHostedService<PriceWorker>();

using var host = builder.Build();
```
<!-- endsnippet -->

Each object that the host needs gets such a registration. The services of the host then ask for it in their constructors, and know nothing of Spring.NET:

<!-- snippet: host-worker title="PriceWorker.cs" {1} -->
```csharp title="PriceWorker.cs" {1}
public class PriceWorker(IPricing pricing) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Console.WriteLine(pricing.Price("book"));
        return Task.CompletedTask;
    }
}
```
<!-- endsnippet -->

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

The scopes `request` and `session` of Spring.NET belong to [Web Forms](../../3.x/web-framework/object-scopes.md), and do not exist here.

## Start and end

- The container starts when something first asks for it. Until then, a mistake in its configuration stays hidden, and its listeners and schedulers do nothing. Ask for `IApplicationContext` before `Run()`, as above.
- The host disposes the container at the end.
- Both sides dispose an object that they share. Its `Dispose` must allow a second call.
- In tests that build several hosts, set `Spring.LogManager.LoggerFactory` to `null` after each. It belongs to the host, and is gone with it.

:::caution[Share singletons only]
Do not give a *scoped* service, such as a `DbContext`, to the container. It would live as long as the application, and be used by several threads at once.
:::
