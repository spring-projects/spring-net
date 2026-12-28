---
title: ASP.NET MVC 5 and Web API 2
description: Let the container create the controllers and fill the action filters.
---

Install `Spring.Web.Mvc5`, register the container in `Web.config`, and derive the application class from [`SpringMvcApplication`](api:Spring.Web.Mvc.SpringMvcApplication). The container then creates the controllers of MVC and Web API that it knows.

<!-- snippet: mvc5-config title="Web.config" -->
```xml title="Web.config"
<configSections>
  <sectionGroup name="spring">
    <section name="context" type="Spring.Context.Support.WebContextHandler, Spring.Web" />
  </sectionGroup>
</configSections>

<spring>
  <context>
    <resource uri="~/objects.config" />
  </context>
</spring>

<system.webServer>
  <modules>
    <add name="Spring" type="Spring.Context.Support.WebSupportModule, Spring.Web" />
  </modules>
</system.webServer>
```
<!-- endsnippet -->

If the application stops with "Could not load file or assembly", `Web.config` lacks a [binding redirect](../upgrade/binding-redirects.md). The build doesn't write them for web projects.

<!-- snippet: mvc5-application title="Global.asax.cs" {1} -->
```csharp title="Global.asax.cs" {1}
public class ShopApplication : SpringMvcApplication
{
    protected void Application_Start()
    {
        RouteTable.Routes.MapHttpRoute("Api", "api/{controller}");
        RouteTable.Routes.MapRoute("Default", "{controller}/{action}", new { action = "Index" });
    }
}
```
<!-- endsnippet -->

<!-- snippet: mvc5-controllers title="Controllers.cs" {1,6} -->
```csharp title="Controllers.cs" {1,6}
public class OrdersController(OrderRepository orders) : Controller
{
    public ActionResult Index() => Content(string.Join(", ", orders.OpenOrders()));
}

public class OrdersApiController(OrderRepository orders) : ApiController
{
    public IEnumerable<string> Get() => orders.OpenOrders();
}
```
<!-- endsnippet -->

<!-- snippet: mvc5-objects title="objects.config" {3,7} -->
```xml title="objects.config" {3,7}
<object id="orderRepository" type="Shop.Mvc5.OrderRepository, Shop" />

<object type="Shop.Mvc5.OrdersController, Shop" singleton="false">
  <constructor-arg ref="orderRepository" />
</object>

<object type="Shop.Mvc5.OrdersApiController, Shop" singleton="false">
  <constructor-arg ref="orderRepository" />
</object>
```
<!-- endsnippet -->

:::caution[Never leave out singleton="false"]
MVC wants a new controller for each request. A singleton answers the first one, and fails for the second.
:::

- MVC creates the controllers that the container doesn't know, as before. They need a constructor without parameters.
- Name the files `.config`, because [IIS delivers `.xml` files](web-forms.md) to everyone.
- [Request and session scope](web-scopes.md) work here too.
- The container starts after `Application_Start`, so code there can't use it. It is ready in the first request.
- An override of `Application_BeginRequest` must call the base method, which connects MVC with the container.

## Find controllers by scanning

<!-- snippet: mvc5-scan-class title="ProductsController.cs" {1,6} -->
```csharp title="ProductsController.cs" {1,6}
[Component, Scope(ObjectScope.Prototype)]
public class ProductsController : Controller
{
    private readonly OrderRepository _orders;

    [Autowired]
    public ProductsController(OrderRepository orders) => _orders = orders;

    public ActionResult Index() => Content(_orders.OpenOrders().Count + " products");
}
```
<!-- endsnippet -->

<!-- snippet: mvc5-scan title="objects.config" -->
```xml title="objects.config"
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context">

  <context:component-scan base-assemblies="Shop">
    <context:include-filter type="regex" expression="^Shop\.Mvc5\." />
  </context:component-scan>

</objects>
```
<!-- endsnippet -->

See [Find objects by scanning](../container/scanning.md) for the filters.

## Fill action filters

.NET creates attributes, so a filter gets its objects in properties:

<!-- snippet: mvc5-filter title="OrderCountAttribute.cs" {3} -->
```csharp title="OrderCountAttribute.cs" {3}
public class OrderCountAttribute : ActionFilterAttribute
{
    public OrderRepository Orders { get; set; }

    public override void OnActionExecuted(ActionExecutedContext context)
        => context.HttpContext.Response.AddHeader("X-Orders", Orders.OpenOrders().Count.ToString());
}
```
<!-- endsnippet -->

An abstract definition with the full name of its type fills it:

<!-- snippet: mvc5-filter-xml title="objects.config" -->
```xml title="objects.config"
<object name="Shop.Mvc5.OrderCountAttribute" abstract="true">
  <property name="Orders" ref="orderRepository" />
</object>
```
<!-- endsnippet -->

This works in MVC only, and only for controllers from this factory. Set it in `Application_Start`:

<!-- snippet: mvc5-filter-factory title="Global.asax.cs" -->
```csharp title="Global.asax.cs"
ControllerBuilder.Current.SetControllerFactory(new SpringControllerFactory());
```
<!-- endsnippet -->

:::danger[Only singletons in a filter]
MVC uses the same filter object for all requests, also at the same time. An object with request or session scope in its property can be that of another visitor. Keep nothing about a request in its fields either.
:::

The factory looks for an object with the name of the controller first. An object `cart` then hides `CartController`, and `/cart` fails.

## Avoid child containers in Web API

`AddChildApplicationContextConfigurationLocation` of the resolver creates another container for each request, and nothing disposes it. Use request scope for objects of one request. Controllers in such a child container also don't get the `[Autowired]` injection or the auto-proxies of the parent: see [child containers](../container/index.md#give-it-a-parent). The example [Spring.Mvc5QuickStart](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.Mvc5QuickStart) has controllers of both kinds, and such a container.

## The way out

Controllers with constructor injection move to ASP.NET Core with few changes. There, [its own container creates them](../upgrade/web-applications.md), and Spring.NET supplies the services.
