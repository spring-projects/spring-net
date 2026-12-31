---
title: "Web Forms: inject pages, controls and handlers"
description: Fill user controls, master pages, all controls of a type, HTTP handlers and modules.
---

A definition whose `type` is a file name fills everything that is made from this file: a page, a user control or a master page. [Set up the container](web-forms.md) first.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsInjectionTests.cs#web-forms-injection-control{3}[OrderCount.ascx.cs]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/injection.config#web-forms-injection-control-xml{xml}[objects.config]

The page that uses the control needs no definition. It makes no difference whether the control is in the markup, in a master page or loaded with `LoadControl`. The values are there before the `Init` event of the control.

## All controls of a type

An abstract definition with the full name of a type fills each control of this type, on all pages:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/injection.config#web-forms-injection-textbox{xml}[objects.config]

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

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsInjectionTests.cs#web-forms-injection-handler{3}[OrderHandler.cs]

`MappingHandlerFactory` finds the object by the address, in a map of regular expressions:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/more.config#web-forms-injection-handler-config{xml}[Web.config, in system.webServer/handlers]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/injection.config#web-forms-injection-handler-xml{4 xml}[objects.config]

- An address without an entry gets the status 404. With `path="*.ashx"`, that includes the `.ashx` files you already have. To keep them working, write the exact name into `path`, such as `orders.ashx`.
- The handler is a singleton here, and serves many requests at once. If it keeps data of one request in fields, add `singleton="false"` and return `false` from `IsReusable`. With `true`, the factory keeps the handler for the next requests to the same address, whatever the definition says.

## HTTP modules

ASP.NET creates the modules, and `HttpApplicationConfigurer` fills them. The key is the name of the module in `Web.config`:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/injection.config#web-forms-injection-module-xml{4 xml}[objects.config]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/more.config#web-forms-injection-module-config{xml}[Web.config, in system.webServer/modules]

List it below the module `Spring`. Then the values are there when its `Init` runs. A key without a module stops the application.

## The way out

In ASP.NET Core, controllers, view components and middleware get their services in the constructor. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
