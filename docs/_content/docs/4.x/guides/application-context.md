---
title: Messages and resources in the application context
description: A Windows program that gets texts in two languages, an image and property values from .resx files through the container.
---

This program gets texts in two languages, an image and the values of an object from `.resx` files, through the container.

## Run it

It needs Windows, because it uses Windows Forms:

```sh
cd examples/Spring/Spring.IoCQuickStart.AppContext/src
dotnet run
```

A window shows the image and lines such as these:

```text
Current culture resolved message = Hello Mr. Anderson
Spanish culture resolved message = Hola Mr. Anderson
Current culture resolved message = Hello Mrs. Anderson
Spanish culture resolved message = Hola Senora Anderson
Person = [Name=John, Age=35]
```

## Name the resources

The container looks for an object called `messageSource`:

<!-- snippet: application-context-objects title="App.config" {1} -->
```xml title="App.config" {1}
<object name="messageSource" type="Spring.Context.Support.ResourceSetMessageSource, Spring.Core">
  <property name="resourceManagers">
    <list>
      <value>Spring.IocQuickStart.AppContext.Images, Spring.IocQuickStart.AppContext</value>
      <ref object="myResourceManager" />
    </list>
  </property>
</object>
```
<!-- endsnippet -->

It lists `Images.resx` by name, and `MyResource.resx` through another object. The name is enough.

## Read a text

`HelloMessage` is `Hello {0} {1}` in `MyResource.resx`, and `Hola {0} {1}` in `MyResource.es.resx`:

<!-- snippet: application-context-message title="Program.cs" -->
```csharp title="Program.cs"
string esMsg = ctx.GetMessage(Keys.HELLO_MESSAGE,
                              spanishCultureInfo,
                              "Mr.", "Anderson");
```
<!-- endsnippet -->

An argument can be a key, too. `FemaleGreeting` becomes `Mrs.` or `Senora`:

<!-- snippet: application-context-nested+application-context-nested-call title="Program.cs" {2,6} -->
```csharp title="Program.cs" {2,6}
string[] codes = {Keys.FEMALE_GREETING};
DefaultMessageSourceResolvable dmr = new DefaultMessageSourceResolvable(codes, null);

esMsg = ctx.GetMessage(Keys.HELLO_MESSAGE,
                       spanishCultureInfo,
                       dmr, "Anderson");
```
<!-- endsnippet -->

## Read other resources

| Call | Result |
|---|---|
| `ctx.GetResourceObject("bubblechamber")` | The image in `Images.resx` |
| `ctx.ApplyResources(p, "person", culture)` | Sets `Name` and `Age` of `p` to the values `person.Name` and `person.Age` in `Person.resx` |

`ApplyResources` doesn't use the list above. It reads the `.resx` file with the namespace and name of the class, here `Person`.

Your own classes should ask for an `IMessageSource` instead of the container: see [Localize messages](../container/messages.md).

The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.IoCQuickStart.AppContext).
