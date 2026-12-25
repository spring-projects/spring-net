---
title: Localize messages
description: Read texts in the language of the user from .resx files.
---

Define an object with the name `messageSource`, and ask it for texts by key and culture. The texts are in the usual `.resx` files:

| Key | `MessagesTexts.resx` | `MessagesTexts.fi.resx` |
|---|---|---|
| `OrderShipped` | `Order {0} ships on {1:d}.` | `Tilaus {0} lähtee {1:d}.` |

A class asks for an [`IMessageSource`](api:Spring.Context.IMessageSource):

<!-- snippet: messages-class title="ShippingMail.cs" {4} -->
```csharp title="ShippingMail.cs" {4}
public class ShippingMail(IMessageSource messages)
{
    public string Subject(int order, DateTime day, CultureInfo customer)
        => messages.GetMessage("OrderShipped", customer, order, day);
}
```
<!-- endsnippet -->

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: messages-code title="MessageConfiguration.cs" {5,8} -->
```csharp title="MessageConfiguration.cs" {5,8}
[Configuration]
public class MessageConfiguration
{
    // The name matters: the container looks for an object called messageSource.
    [ObjectDef(Names = "messageSource")]
    public virtual IMessageSource MessageSource() => new ResourceSetMessageSource
    {
        ResourceManagers = [new ResourceManager("Shop.Container.MessagesTexts", typeof(ShippingMail).Assembly)]
    };

    [ObjectDef]
    public virtual ShippingMail ShippingMail() => new ShippingMail(MessageSource());
}
```
<!-- endsnippet -->

:::

:::tab[XML]

The value is the name of the resource, then the assembly:

<!-- snippet: messages-xml title="objects.xml" {2,5} -->
```xml title="objects.xml" {2,5}
<!-- The id matters: the container looks for an object called messageSource. -->
<object id="messageSource" type="Spring.Context.Support.ResourceSetMessageSource, Spring.Core">
  <property name="ResourceManagers">
    <list>
      <value>Shop.Container.MessagesTexts, Shop</value>
    </list>
  </property>
</object>

<object id="shippingMail" type="Shop.Messages.ShippingMail, Shop">
  <constructor-arg ref="messageSource" />
</object>
```
<!-- endsnippet -->

:::

::::

The name of the resource is the root namespace of the project, the folders and the file name without `.resx`.

The culture also decides how numbers and dates look. Without a culture, `GetMessage` uses `CultureInfo.CurrentUICulture`.

The container is an `IMessageSource`, too, so `context.GetMessage("OrderShipped", 7, day)` works.

## When a text is missing

`GetMessage` looks in the culture, then in its parent (`fi-FI`, `fi`), then in the file without a culture. If the key is nowhere, it throws a `NoSuchMessageException`. Pass a text of your own to avoid that:

<!-- snippet: messages-default title="Program.cs" -->
```csharp title="Program.cs"
var text = context.GetMessage("Nothing", "Thank you, {0}", CultureInfo.CurrentUICulture, "Ada");
```
<!-- endsnippet -->

With `UseCodeAsDefaultMessage` set to `true` on the message source, the key itself is the text.

## Put one message into another

An argument can be a key. It is looked up in the same culture:

<!-- snippet: messages-nested title="Program.cs" -->
```csharp title="Program.cs"
var field = new DefaultMessageSourceResolvable("Email");
var text = context.GetMessage("Required", CultureInfo.CurrentUICulture, field);
```
<!-- endsnippet -->

With `Required` as `{0} is required.` and `Email` as `The email address`, the text is `The email address is required.`

If there is no text for `Email`, its place stays empty, without an exception. `new DefaultMessageSourceResolvable(["Email"], [], "Email")` shows the key instead.

## Other sources

- For texts in a database, derive from [`AbstractMessageSource`](api:Spring.Context.Support.AbstractMessageSource).
- For tests, [`StaticMessageSource`](api:Spring.Context.Support.StaticMessageSource) takes texts from code. It knows only the exact culture, not its parent.
- For Web Forms, read [Localize pages](../net-framework/web-forms-localization.md).
