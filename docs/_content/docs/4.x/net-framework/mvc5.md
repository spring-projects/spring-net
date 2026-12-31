---
title: ASP.NET MVC 5 and Web API 2
description: Let the container create the controllers and fill the action filters.
---

Install `Spring.Web.Mvc5`, register the container in `Web.config`, and derive the application class from [`SpringMvcApplication`](api:Spring.Web.Mvc.SpringMvcApplication). The container then creates the controllers of MVC and Web API that it knows.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5/web.config#mvc5-config{xml}[Web.config]

If the application stops with "Could not load file or assembly", `Web.config` lacks a [binding redirect](../upgrade/binding-redirects.md). The build doesn't write them for web projects.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5Tests.cs#mvc5-application{1}[Global.asax.cs]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5Tests.cs#mvc5-controllers{1,6}[Controllers.cs]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5/objects.config#mvc5-objects{3,7 xml}[objects.config]

:::caution[Never leave out singleton="false"]
MVC wants a new controller for each request. A singleton answers the first one, and fails for the second.
:::

- MVC creates the controllers that the container doesn't know, as before. They need a constructor without parameters.
- Name the files `.config`, because [IIS delivers `.xml` files](web-forms.md) to everyone.
- [Request and session scope](web-scopes.md) work here too.
- The container starts after `Application_Start`, so code there can't use it. It is ready in the first request.
- An override of `Application_BeginRequest` must call the base method, which connects MVC with the container.

## Find controllers by scanning

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5Tests.cs#mvc5-scan-class{1,6}[ProductsController.cs]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5/scan.config#mvc5-scan{xml}[objects.config]

See [Find objects by scanning](../container/scanning.md) for the filters.

## Fill action filters

.NET creates attributes, so a filter gets its objects in properties:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5Tests.cs#mvc5-filter{3}[OrderCountAttribute.cs]

An abstract definition with the full name of its type fills it:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5/objects.config#mvc5-filter-xml{xml}[objects.config]

This works in MVC only, and only for controllers from this factory. Set it in `Application_Start`:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/Mvc5Tests.cs#mvc5-filter-factory[Global.asax.cs]

:::danger[Only singletons in a filter]
MVC uses the same filter object for all requests, also at the same time. An object with request or session scope in its property can be that of another visitor. Keep nothing about a request in its fields either.
:::

The factory looks for an object with the name of the controller first. An object `cart` then hides `CartController`, and `/cart` fails.

## Avoid child containers in Web API

`AddChildApplicationContextConfigurationLocation` of the resolver creates another container for each request, and nothing disposes it. Use request scope for objects of one request. Controllers in such a child container also don't get the `[Autowired]` injection or the auto-proxies of the parent: see [child containers](../container/index.md#give-it-a-parent). The example [Spring.Mvc5QuickStart](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.Mvc5QuickStart) has controllers of both kinds, and such a container.

## The way out

Controllers with constructor injection move to ASP.NET Core with few changes. There, [its own container creates them](../upgrade/web-applications.md), and Spring.NET supplies the services.
