---
title: Convert values
description: How text in XML, settings and [Value] becomes a number, a date or a class of your own.
---

The container converts text to the type of the property or parameter with the [`TypeConverter`](https://learn.microsoft.com/dotnet/api/system.componentmodel.typeconverter) of that type. For a class of your own, write one:

<<< @/test/Spring/Spring.Documentation.Tests/Container/TypeConversionTests.cs#type-conversion-converter{1,10}[Money.cs]

Text now becomes `Money` wherever the container needs one:

<<< @/test/Spring/Spring.Documentation.Tests/Container/type-conversion.xml#type-conversion-xml{2}[objects.xml]

This happens to values in XML, to [`${…}`](settings.md) and in [expressions](expressions.md). The text of `[Value]` is an expression, unless it has a `${…}`, so a text there needs quotes of its own: `[Value("'30s'")]`. A `[Configuration]` class sets real values, so nothing is converted there.

When the text does not fit, the creation of the object fails with an `ObjectCreationException` that names the property and the type it needs.

## A class that you do not own

You cannot put `[TypeConverter]` on it. Register the converter before the container starts:

<<< @/test/Spring/Spring.Documentation.Tests/Container/TypeConversionTests.cs#type-conversion-register[Program.cs]

The registration holds for the whole process, not for one container.

## What works without your help

Numbers, `bool`, enums, `Guid`, `DateTime`, `Type`, nullable types and [resources](resources.md) work. Some types have rules:

| Type | Text |
|---|---|
| `TimeSpan` | `30s`, `5m`, `100ms` or `00:05:00`. A bare `5` is five **days** |
| Enum flags | `Saturday,Sunday` |
| `string[]` | `a,b`. A space after the comma stays in the text |
| `Uri` | An absolute address only |
| `FileInfo` | A path, without `file://` |
| `Color` | `255,0,0`. A name such as `Red` works on .NET Framework only |
| `DateOnly`, `TimeOnly`, `Version` | On modern .NET only |

[Converters and variable sources](../reference/converters-and-variables.md) has all of them.

:::caution[Numbers and dates depend on the culture]
The culture of the thread is tried first, then the invariant one. `02/03/2026` is February or March, depending on the server. Write dates as `2026-03-02`, and numbers with a point. Only a culture with another calendar, such as Thai or Persian, reads this date as another year.
:::
