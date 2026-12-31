---
title: Move a Web Forms or MVC 5 application
description: Stay on .NET Framework with version 4, or keep the container and replace the web layer.
---

`Spring.Web`, `Spring.Web.Mvc5` and `Spring.Web.Conversation.NHibernate5` run on .NET Framework only, because Web Forms and MVC 5 do. There is no version for ASP.NET Core, and none is planned.

You have two choices, and the first is a good one.

## Stay on .NET Framework

Spring.NET 4 supports .NET Framework 4.7.2 and later, with all three packages. [Upgrade to 4.0](3-to-4.md), add the [binding redirects](binding-redirects.md), and you are done.

## Replace the web layer, keep the rest

The objects behind the pages do not know the web: services, data access, transactions. They move with their configuration, as described in [Move from .NET Framework to modern .NET](to-modern-dotnet.md). Only the web layer is new.

### 1. Separate the configuration

Put the objects of the web layer and all others into different files. The file for the services must not name `Spring.Web`, a page or a controller:

```xml title="web.config"
<spring>
  <context>
    <resource uri="~/config/services.config" />
    <resource uri="~/config/web-layer.config" />
  </context>
</spring>
```

Name these files `.config`: IIS never delivers such a file, but it delivers an `.xml` file to everyone who asks for it.

Move the services into a library, and build it for both `net472` and `net10.0`. This is worth doing even if you stop here.

### 2. Write the new web layer in ASP.NET Core

Let its own container create the controllers. Give it the service objects from Spring.NET, as shown in [Use Spring.NET with the .NET Generic Host](../container/host.md#in-aspnet-core). A controller then asks for a service in its constructor, and does not know where it comes from.

### 3. Replace the features of Spring.Web

| In Spring.Web | In ASP.NET Core |
|---|---|
| Injection into pages, controls and MVC controllers | Constructor injection |
| `scope="request"` | A scoped service |
| `scope="session"` | Session state, with small values only |
| `scope="application"` | A singleton |
| Data binding of `Spring.Web.UI.Page` | Model binding |
| Validation on a page | Validation attributes; or call the `IValidator` of Spring.NET from the controller |
| Result mapping | Routing and `RedirectToAction` |
| Localizers and culture resolvers | Request localization |
| `OpenSessionInViewModule` | Nothing similar. Load what the view needs in the service method |
| Conversations | Nothing similar. Keep the state in the database |

### 4. Switch page by page

Both applications can run behind one address, with the new one passing on what it does not have yet. Microsoft describes this as [incremental migration](https://learn.microsoft.com/aspnet/core/migration/fx-to-core/). As both use the same service library, they behave the same.

## Look out for

- **Scoped objects.** Spring.NET has no scope per request in ASP.NET Core. An object that keeps data of one user must be a scoped service of ASP.NET Core, not an object of the container.
- **`HttpContext.Current`** does not exist. Service classes that read it need the value as a parameter.
- **Async.** ASP.NET Core invites you to write async code from end to end. `[Transaction]` supports that [only with `TxScopeTransactionManager`](../aspects/async.md#transactions).
