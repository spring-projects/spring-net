---
title: Request, session and application scope
description: Keep an object for one request or one visitor of an ASP.NET application.
---

`scope` in a definition says how long an object lives, and who shares it:

| `scope` | One object for |
|---|---|
| `application` | the application. This is the default |
| `session` | each visitor |
| `request` | each request. It is disposed at the end |

<!-- snippet: web-scopes-xml title="objects.config" {1} -->
```xml title="objects.config" {1}
<object id="cart" type="Shop.WebScopes.Cart, Shop" scope="session" />

<object type="CartPage.aspx">
  <property name="Cart" ref="cart" />
</object>
```
<!-- endsnippet -->

:::danger[Not into a singleton]
A singleton can't have a property `Cart`. The container creates singletons when the application starts, without a session, so no page works: "requires a valid Session". With `lazy-init="true"` it starts, but the singleton keeps the cart of the first visitor and shows it to all others.

An object with `request` scope gives no error at all: the singleton keeps the one of the first request, which is disposed when that request ends.
:::

Let a singleton ask for the cart each time:

<!-- snippet: web-scopes-lookup-class title="Totals.cs" {3} -->
```csharp title="Totals.cs" {3}
public abstract class Totals
{
    protected abstract Cart CurrentCart();

    public int Count() => CurrentCart().Products.Count;
}
```
<!-- endsnippet -->

<!-- snippet: web-scopes-lookup title="objects.config" -->
```xml title="objects.config"
<object id="totals" type="Shop.WebScopes.Totals, Shop">
  <lookup-method name="CurrentCart" object="cart" />
</object>
```
<!-- endsnippet -->

- The scopes need [`WebSupportModule`](web-forms.md), and work with [MVC 5](mvc5.md) too.
- Outside a request, also after `ConfigureAwait(false)`, creating such an object fails with an `ObjectCreationException`.
- An [HTTP handler](web-forms-injection.md#http-handlers) can't have a property with `session` scope: it is created before the session is loaded. Implement `IRequiresSessionState`, and get the object in `ProcessRequest`, with `ContextRegistry.GetContext().GetObject<Cart>("cart")`.
- Objects with `session` scope are in the session of ASP.NET. They are disposed when it ends, but only if it is kept in the process. Otherwise their classes must be `[Serializable]`, and nothing disposes them.
- For [scanning](../container/scanning.md), put `[Scope(ObjectScope.Session)]` on the class. On an `[ObjectDef]` method it doesn't work.

In ASP.NET Core, use [scoped services and session state](../upgrade/web-applications.md).
