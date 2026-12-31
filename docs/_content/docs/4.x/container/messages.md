---
title: Localize messages
description: Read texts in the language of the user from .resx files.
---

Define an object with the name `messageSource`, and ask it for texts by key and culture. The texts are in the usual `.resx` files:

| Key | `MessagesTexts.resx` | `MessagesTexts.fi.resx` |
|---|---|---|
| `OrderShipped` | `Order {0} ships on {1:d}.` | `Tilaus {0} lähtee {1:d}.` |

A class asks for an [`IMessageSource`](api:Spring.Context.IMessageSource):

<<< @/test/Spring/Spring.Documentation.Tests/Container/MessagesTests.cs#messages-class{4}[ShippingMail.cs]

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/MessagesTests.cs#messages-code{5,8}[MessageConfiguration.cs]

:::

:::tab[XML]

The value is the name of the resource, then the assembly:

<<< @/test/Spring/Spring.Documentation.Tests/Container/messages.xml#messages-xml{2,5}[objects.xml]

:::

::::

The name of the resource is the root namespace of the project, the folders and the file name without `.resx`.

The culture also decides how numbers and dates look. Without a culture, `GetMessage` uses `CultureInfo.CurrentUICulture`.

The container is an `IMessageSource`, too, so `context.GetMessage("OrderShipped", 7, day)` works.

## When a text is missing

`GetMessage` looks in the culture, then in its parent (`fi-FI`, `fi`), then in the file without a culture. If the key is nowhere, it throws a `NoSuchMessageException`. Pass a text of your own to avoid that:

<<< @/test/Spring/Spring.Documentation.Tests/Container/MessagesTests.cs#messages-default[Program.cs]

With `UseCodeAsDefaultMessage` set to `true` on the message source, the key itself is the text.

## Put one message into another

An argument can be a key. It is looked up in the same culture:

<<< @/test/Spring/Spring.Documentation.Tests/Container/MessagesTests.cs#messages-nested[Program.cs]

With `Required` as `{0} is required.` and `Email` as `The email address`, the text is `The email address is required.`

If there is no text for `Email`, its place stays empty, without an exception. `new DefaultMessageSourceResolvable(["Email"], [], "Email")` shows the key instead.

## Other sources

- For texts in a database, derive from [`AbstractMessageSource`](api:Spring.Context.Support.AbstractMessageSource).
- For tests, [`StaticMessageSource`](api:Spring.Context.Support.StaticMessageSource) takes texts from code. It knows only the exact culture, not its parent.
- For Web Forms, read [Localize pages](../net-framework/web-forms-localization.md).
