---
title: "Web Forms: results and client scripts"
description: Name what a page can lead to, decide in the configuration where that is, and add scripts to the head.
---

Derive the page from [`Spring.Web.UI.Page`](api:Spring.Web.UI.Page) and report a result by name. The configuration says which page follows.

<!-- snippet: web-forms-navigation-page title="Checkout.aspx.cs" {5} -->
```csharp title="Checkout.aspx.cs" {5}
public partial class Checkout : Spring.Web.UI.Page
{
    public string OrderId { get; set; } = "A 7";

    protected void Pay(object sender, EventArgs e) => SetResult("paid");
}
```
<!-- endsnippet -->

<!-- snippet: web-forms-navigation-xml title="objects.config" {4} -->
```xml title="objects.config" {4}
<object type="Checkout.aspx">
  <property name="Results">
    <dictionary>
      <entry key="paid" value="redirect:Receipt.aspx?order=${OrderId}" />
      <entry key="empty" value="CartPage.aspx" />
    </dictionary>
  </property>
</object>
```
<!-- endsnippet -->

`${OrderId}` is an [expression](../container/expressions.md) on the page. Its value is encoded for the address: `/shop/Receipt.aspx?order=A+7`.

| Prefix | What it does |
|---|---|
| `transfer:`, or none | Runs the other page in the same request, with the posted form. Parameters are in `Context.Items`, not in the query string |
| `transferNoPreserve:` | The same, without the form |
| `redirect:` | Sends the browser there |
| `redirectNoAbort:` | The same, but the rest of the page still runs |

- After a change, prefer `redirect:`. The user can then reload the next page without sending the form again.
- A name without an entry fails with an `ArgumentOutOfRangeException`.
- For a link, `GetResultUrl("paid")` returns the address.

## Scripts and styles

Put `<spring:Head runat="server" />` into the `<head runat="server">` of the page. The prefix `spring` must be [registered in `Web.config`](web-forms.md#register-the-controls) once. Then call, before the page is rendered:

<!-- snippet: web-forms-navigation-scripts title="In Page_Load" -->
```csharp title="In Page_Load"
RegisterStyleFile("checkout", "checkout.css");
RegisterHeadScriptFile("checkout", "checkout.js");
RegisterHeadScriptBlock("order", "var order = 'A7';");
```
<!-- endsnippet -->

Files are taken from the folders `CSS` and `Scripts` of the application. The properties `CssRoot` and `ScriptsRoot` of the page change that. The first argument is a key: a control that registers the same script twice adds it once.

## The way out

In ASP.NET Core, a controller returns `RedirectToAction`, and a layout holds the scripts. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
