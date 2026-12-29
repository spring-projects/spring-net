---
title: "Web Forms: set up the container"
description: Start the container from Web.config and let it fill the properties of your pages.
---

Install the package `Spring.Web`, then register a section, a module and a handler in `Web.config`. The container starts with the application and fills the properties of your pages.

<!-- snippet: web-forms-config title="Web.config" {5,11,22,25} -->
```xml title="Web.config" {5,11,22,25}
<configuration>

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

  <system.web>
    <compilation targetFramework="4.7.2" />
    <httpRuntime targetFramework="4.7.2" />
  </system.web>

  <system.webServer>
    <modules>
      <add name="Spring" type="Spring.Context.Support.WebSupportModule, Spring.Web" />
    </modules>
    <handlers>
      <add name="SpringPages" verb="*" path="*.aspx" type="Spring.Web.Support.PageHandlerFactory, Spring.Web" />
    </handlers>
  </system.webServer>

</configuration>
```
<!-- endsnippet -->

| Entry | What it does |
|---|---|
| `WebContextHandler` | Creates the container from the files in `<resource>` |
| `WebSupportModule` | Starts it with the application. [Scopes](web-scopes.md) need it too |
| `PageHandlerFactory` | Fills each page before ASP.NET runs it |

An application pool in classic mode reads modules and handlers from other places: put the same entries into `<httpModules>` and `<httpHandlers>` of `<system.web>`, without `name` for the handler.

:::caution[Name the files `.config`]
IIS never delivers a `.config` file. It delivers an `.xml` file to everyone who asks for it, with the passwords in it.
:::

If the application stops with "Could not load file or assembly", `Web.config` lacks a [binding redirect](../upgrade/binding-redirects.md). The build doesn't write them for web projects.

## Fill a page

Give the page a public property. It needs no base class:

<!-- snippet: web-forms-page title="Orders.aspx.cs" {3} -->
```csharp title="Orders.aspx.cs" {3}
public partial class Orders : System.Web.UI.Page
{
    public IOrderRepository Repository { get; set; }

    protected void Page_Load(object sender, EventArgs e)
    {
        OrderList.DataSource = Repository.OpenOrders();
        OrderList.DataBind();
    }
}
```
<!-- endsnippet -->

Describe the page by its file name:

<!-- snippet: web-forms-objects title="objects.config" {5-7} -->
```xml title="objects.config" {5-7}
<objects xmlns="http://www.springframework.net">

  <object id="orderRepository" type="Shop.WebForms.InMemoryOrderRepository, Shop" />

  <object type="Orders.aspx">
    <property name="Repository" ref="orderRepository" />
  </object>

</objects>
```
<!-- endsnippet -->

The property has its value in all events of the page, from `PreInit` on. ASP.NET creates pages, so constructor injection isn't possible. A page without a definition works as before.

For a page in a folder, write the path from the root of the application:

<!-- snippet: web-forms-folder title="objects.config" -->
```xml title="objects.config"
<object type="~/Admin/Report.aspx">
  <property name="Repository" ref="orderRepository" />
</object>
```
<!-- endsnippet -->

## Give a folder its own container

The `Web.config` of a subfolder can have a `<context>` too. The sections stay declared in the root:

<!-- snippet: web-forms-folder-config title="Admin/Web.config" -->
```xml title="Admin/Web.config"
<configuration>
  <spring>
    <context>
      <resource uri="~/Admin/objects.config" />
    </context>
  </spring>
</configuration>
```
<!-- endsnippet -->

This container fills the pages of the folder. It is a child of the container of the folder above, so its definitions can name the objects there. The other folders don't see what it defines.

It also fills a page that the root defines with its path, such as `~/Admin/Report.aspx`: the root configures the page when it creates it, and the folder's container configures it once more. Relative paths of the definition then start in the folder.

As with every [child container](../container/index.md#give-it-a-parent), placeholder configurers, interceptors and other post-processors of the root don't act on the objects of the folder.

## Register the controls

Some of the next pages use controls such as `<spring:ValidationError>`. The prefix `spring` stands for the controls of `Spring.Web`. Register it once:

<!-- snippet: web-forms-controls title="Web.config, in system.web" -->
```xml title="Web.config, in system.web"
<pages>
  <controls>
    <add tagPrefix="spring" namespace="Spring.Web.UI.Controls" assembly="Spring.Web" />
  </controls>
</pages>
```
<!-- endsnippet -->

## Configure the rest

- **All other objects** are described as in any container. It starts from XML; a `<context:component-scan>` in it also finds [classes with attributes](../container/scanning.md), `[Configuration]` classes among them.
- **More files:** add a `<resource>` for each. `~/` is the root of the application, and `assembly://` reads [from a library](../container/resources.md).
- **Logging:** set the [logger factory](../container/logging.md) in the static constructor of the class in `Global.asax.cs`. That runs before the container starts.
- **Code that isn't a page** can call `ContextRegistry.GetContext()`, but not in `Application_Start`: the container starts after it. Prefer to [inject](web-forms-injection.md) what it needs.

## When it fails

| What you see | Why |
|---|---|
| No page of the application works | The container didn't start. The error names the definition. A definition for a page file that doesn't exist is enough |
| `NullReferenceException` in the page | The page has no definition, or the handler isn't registered |
| "Object named 'orders' must be of type [System.Web.IHttpHandler]" | An object has the name of the page without `.aspx`, in upper or lower case. It is taken for the definition of the page: rename it |

## The way out

Pages can't move to modern .NET, but the objects behind them can, with their configuration. [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md) shows the steps.
