---
title: Convert messages
description: Send and receive objects of your own classes with NMS, as JSON or XML.
---

Give the template and the listener a message converter. Without one, they send and receive these:

| Object | Message |
|---|---|
| `string` | Text |
| `byte[]` | Bytes |
| `IDictionary` with string keys and simple values, but no `decimal` | Map |

Any other object fails, with a `MessageConversionException` or an `NMSException`. On .NET Framework, `[Serializable]` classes work too, but then only .NET Framework can read them.

## Send JSON

There is no converter for JSON in the package. Write one:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#message-converters-json[JsonMessageConverter.cs]

List each class that you accept, as here. A sender should never be able to name the type that your application creates.

Set it on both sides:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#message-converters-configuration[ShopConfiguration.cs]

Then set `MessageListener = Listener()` on the [listener container](receive-messages.md).

## Send XML

`XmlMessageConverter` is in the package and uses the `XmlSerializer` of .NET. It sends the name of the class along, without its namespace. Tell the receiver where to look for it:

<<< @/test/Spring/Spring.Documentation.Tests/Integration/NmsSample.cs#message-converters-xml

If the receiver can't read a message, this counts as a [failure of the handler](receive-messages.md).
