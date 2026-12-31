---
title: "Web Forms: set up the container"
description: Start the container from Web.config and let it fill the properties of your pages.
---

Install the package `Spring.Web`, then register a section, a module and a handler in `Web.config`. The container starts with the application and fills the properties of your pages.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/web.config#web-forms-config{5,11,22,25 xml}[Web.config]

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

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsTests.cs#web-forms-page{3}[Orders.aspx.cs]

Describe the page by its file name:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/objects.config#web-forms-objects{5-7 xml}[objects.config]

The property has its value in all events of the page, from `PreInit` on. ASP.NET creates pages, so constructor injection isn't possible. A page without a definition works as before.

For a page in a folder, write the path from the root of the application:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/folder.config#web-forms-folder{xml}[objects.config]

## Give a folder its own container

The `Web.config` of a subfolder can have a `<context>` too. The sections stay declared in the root:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/Admin/web.config#web-forms-folder-config{xml}[Admin/Web.config]

This container fills the pages of the folder. It is a child of the container of the folder above, so its definitions can name the objects there. The other folders don't see what it defines.

It also fills a page that the root defines with its path, such as `~/Admin/Report.aspx`: the root configures the page when it creates it, and the folder's container configures it once more. Relative paths of the definition then start in the folder.

As with every [child container](../container/index.md#give-it-a-parent), placeholder configurers, interceptors and other post-processors of the root don't act on the objects of the folder.

## Register the controls

Some of the next pages use controls such as `<spring:ValidationError>`. The prefix `spring` stands for the controls of `Spring.Web`. Register it once:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/more.config#web-forms-controls{xml}[Web.config, in system.web]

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
