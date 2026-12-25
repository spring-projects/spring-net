---
title: "Web Forms: inject pages, controls and handlers"
description: Fill user controls, master pages, all controls of a type, HTTP handlers and modules.
---

A definition whose `type` is a file name fills everything that is made from this file: a page, a user control or a master page. [Set up the container](web-forms.md) first.

<!-- snippet: web-forms-injection-control title="OrderCount.ascx.cs" {3} -->
```csharp title="OrderCount.ascx.cs" {3}
public partial class OrderCount : System.Web.UI.UserControl
{
    public IOrderRepository Repository { get; set; }

    protected void Page_Load(object sender, EventArgs e)
        => CountLabel.Text = $"{Repository.OpenOrders().Count} open orders";
}
```
<!-- endsnippet -->

<!-- snippet: web-forms-injection-control-xml title="objects.config" -->
```xml title="objects.config"
<object type="OrderCount.ascx">
  <property name="Repository" ref="orderRepository" />
</object>

<object type="Shop.master">
  <property name="Title" value="My shop" />
</object>
```
<!-- endsnippet -->

The page that uses the control needs no definition. It makes no difference whether the control is in the markup, in a master page or loaded with `LoadControl`. The values are there before the `Init` event of the control.

## All controls of a type

An abstract definition with the full name of a type fills each control of this type, on all pages:

<!-- snippet: web-forms-injection-textbox title="objects.config" -->
```xml title="objects.config"
<object name="System.Web.UI.WebControls.TextBox" abstract="true">
  <property name="MaxLength" value="50" />
</object>
```
<!-- endsnippet -->

It wins over the markup: a `MaxLength` there has no effect any more. Types derived from `TextBox` aren't filled.

To switch injection off for a part of a page, for example a long list, put it into a panel:

```html title="Search.aspx"
<spring:Panel SuppressDependencyInjection="true" runat="server">
  <asp:TextBox ID="Search" runat="server" />
</spring:Panel>
```

The prefix `spring` must be [registered in `Web.config`](web-forms.md#register-the-controls) once.

## HTTP handlers

A handler can be an object of the container:

<!-- snippet: web-forms-injection-handler title="OrderHandler.cs" {3} -->
```csharp title="OrderHandler.cs" {3}
public class OrderHandler : IHttpHandler
{
    public IOrderRepository Repository { get; set; }

    public bool IsReusable => true;

    public void ProcessRequest(HttpContext context)
        => context.Response.Write(string.Join(",", Repository.OpenOrders()));
}
```
<!-- endsnippet -->

`MappingHandlerFactory` finds the object by the address, in a map of regular expressions:

<!-- snippet: web-forms-injection-handler-config title="Web.config, in system.webServer/handlers" -->
```xml title="Web.config, in system.webServer/handlers"
<add name="SpringHandlers" verb="*" path="*.ashx" type="Spring.Web.Support.MappingHandlerFactory, Spring.Web" />
```
<!-- endsnippet -->

<!-- snippet: web-forms-injection-handler-xml title="objects.config" {4} -->
```xml title="objects.config" {4}
<object type="Spring.Web.Support.MappingHandlerFactoryConfigurer, Spring.Web">
  <property name="HandlerMap">
    <dictionary>
      <entry key="/orders\.ashx$" value="orderHandler" />
    </dictionary>
  </property>
</object>

<object id="orderHandler" type="Shop.WebFormsInjection.OrderHandler, Shop">
  <property name="Repository" ref="orderRepository" />
</object>
```
<!-- endsnippet -->

- An address without an entry gets the status 404. With `path="*.ashx"`, that includes the `.ashx` files you already have. To keep them working, write the exact name into `path`, such as `orders.ashx`.
- The handler is a singleton here, and serves many requests at once. If it keeps data of one request in fields, add `singleton="false"` and return `false` from `IsReusable`. With `true`, the factory keeps the handler for the next requests to the same address, whatever the definition says.

## HTTP modules

ASP.NET creates the modules, and `HttpApplicationConfigurer` fills them. The key is the name of the module in `Web.config`:

<!-- snippet: web-forms-injection-module-xml title="objects.config" {4} -->
```xml title="objects.config" {4}
<object type="Spring.Context.Support.HttpApplicationConfigurer, Spring.Web">
  <property name="ModuleTemplates">
    <dictionary>
      <entry key="OrderHeader">
        <object>
          <property name="Repository" ref="orderRepository" />
        </object>
      </entry>
    </dictionary>
  </property>
</object>
```
<!-- endsnippet -->

<!-- snippet: web-forms-injection-module-config title="Web.config, in system.webServer/modules" -->
```xml title="Web.config, in system.webServer/modules"
<add name="OrderHeader" type="Shop.WebFormsInjection.OrderHeaderModule, Shop" />
```
<!-- endsnippet -->

List it below the module `Spring`. Then the values are there when its `Init` runs. A key without a module stops the application.

## The way out

In ASP.NET Core, controllers, view components and middleware get their services in the constructor. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
