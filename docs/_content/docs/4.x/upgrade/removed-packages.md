---
title: Replace what 4.0 removed
description: The packages that have no version 4, how you notice that you use them, and what to use instead.
---

Five packages have no version 4. Each one served a technology that .NET itself did not carry forward, or a library that nobody maintains. Four of them keep working with Spring.NET 3.1; `Spring.Messaging.Ems` already ended with 2.0.1. None can be mixed with version 4.

## At a glance

| Package | Last version | What it was for |
|---|---|---|
| `Spring.Services` | 3.1.1 | .NET Remoting, WCF, web service proxies, the exporter for Enterprise Services, Windows services |
| `Spring.Messaging.Ems` | 2.0.1 | TIBCO EMS |
| `Spring.Web.Extensions` | 3.1.1 | ASP.NET AJAX |
| `Spring.Template.Velocity` | 3.1.1 | NVelocity templates |
| `Spring.Template.Velocity.Castle` | 3.1.1 | The same, with Castle's NVelocity |

## How you notice

A configuration file that uses one of their namespaces stops the container with an `ObjectDefinitionStoreException`:

```text
The 'http://www.springframework.net/remoting' namespace was provided by Spring.Services,
which was removed in Spring.NET 4.0.
```

| Namespace | Was in |
|---|---|
| `http://www.springframework.net/remoting` | `Spring.Services` |
| `http://www.springframework.net/wcf` | `Spring.Services` |
| `http://www.springframework.net/ems` | `Spring.Messaging.Ems` |
| `http://www.springframework.net/nvelocity` | `Spring.Template.Velocity` |

Without a namespace, look for `, Spring.Services` and the other names in `type="…"`.

## What to use instead

In every case, let the container create the replacement as a normal object. Your classes depend on an interface, and do not notice the change.

### .NET Remoting

Modern .NET has no Remoting. Offer the service as an HTTP API or with gRPC, and write a client class that implements the interface your callers use already. Do this while you are on 3.1: the old and the new endpoint can run side by side.

*In 3.x:* [.NET Remoting](../../3.x/remoting.md)

### WCF

On .NET Framework, WCF itself is still there; only the helpers are gone. Host the service with `ServiceHost`, and create a client channel in an `[ObjectDef]` method:

```csharp title="ClientConfiguration.cs"
[ObjectDef]
public virtual IOrderService OrderService() =>
    new ChannelFactory<IOrderService>("orders").CreateChannel();
```

On modern .NET, use the `System.ServiceModel.Http` package for clients and [CoreWCF](https://github.com/CoreWCF/CoreWCF) for services.

*In 3.x:* [Windows Communication Foundation](../../3.x/wcf.md)

### Web service clients and ASMX

`WebServiceProxyFactory` created a client from a service description at run time. Generate the client at build time instead, with Visual Studio, `svcutil.exe` (.NET Framework) or `dotnet-svcutil` (modern .NET), and describe it as an object.

`WebServiceExporter` turned an object into an ASMX service. Write the `.asmx` class by hand, and get the object from the container in it:

```csharp title="Orders.asmx.cs"
[WebService(Namespace = "http://example.com/orders")]
public class Orders : WebService
{
    private readonly OrderService _orders = ContextRegistry.GetContext().GetObject<OrderService>();

    [WebMethod]
    public string Report() => _orders.Report();
}
```

Then remove the `*.asmx` handler of `Spring.Web.Services.WebServiceHandlerFactory` from `web.config`.

*In 3.x:* [Web services](../../3.x/web-services.md)

### Enterprise Services

`EnterpriseServicesExporter` made a COM+ component of an object. On .NET Framework, derive a class from `ServicedComponent` yourself, and get the object from the container in it. Modern .NET has no Enterprise Services.

The [transaction manager for COM+](../net-framework/enterprise-services.md) is still there, in `Spring.Data`. For several databases without COM+, see [distributed transactions](../data/transaction-managers.md#distributed-transactions).

*In 3.x:* [Enterprise Services](../../3.x/enterprise-services.md)

### Windows services

Use the Generic Host with the package `Microsoft.Extensions.Hosting.WindowsServices`, and [put the container into it](../container/host.md). On .NET Framework, derive from `ServiceBase`, create the container in `OnStart`, and dispose it in `OnStop`.

### TIBCO EMS

Use TIBCO's own client library in a class of your own. If you can choose the broker, [`Spring.Messaging.Nms`](../integration/index.md) has the same template and listener classes for ActiveMQ.

*In 3.x:* [TIBCO EMS](../../3.x/messaging-tibco-ems.md)

### ASP.NET AJAX

The exporter made an object callable from JavaScript. Write a Web API 2 controller, which `Spring.Web.Mvc5` can create from the container, and call it with `fetch`.

*In 3.x:* [ASP.NET AJAX](../../3.x/aspnet-ajax.md)

### NVelocity templates

Use a maintained template library directly, such as [Scriban](https://github.com/scriban/scriban) or [Fluid](https://github.com/sebastienros/fluid). The templates have to be rewritten. Both are ordinary objects, and need no integration.

*In 3.x:* [Template engine support](../../3.x/templating.md)

## If you cannot replace it now

Stay on 3.1. Do not mix: a package of version 3 needs `Spring.Core` 3, and fails with version 4 when it calls something that changed.
