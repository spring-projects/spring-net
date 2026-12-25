---
title: Convert values
description: How text in XML, settings and [Value] becomes a number, a date or a class of your own.
---

The container converts text to the type of the property or parameter with the [`TypeConverter`](https://learn.microsoft.com/dotnet/api/system.componentmodel.typeconverter) of that type. For a class of your own, write one:

<!-- snippet: type-conversion-converter title="Money.cs" {1,10} -->
```csharp title="Money.cs" {1,10}
[TypeConverter(typeof(MoneyConverter))]
public class Money(decimal amount, string currency)
{
    public decimal Amount => amount;

    public string Currency => currency;
}

// Reads text such as "12.50 EUR".
public class MoneyConverter : TypeConverter
{
    public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
    {
        var parts = ((string) value).Split(' ');
        return new Money(decimal.Parse(parts[0], CultureInfo.InvariantCulture), parts[1]);
    }
}
```
<!-- endsnippet -->

Text now becomes `Money` wherever the container needs one:

<!-- snippet: type-conversion-xml title="objects.xml" {2} -->
```xml title="objects.xml" {2}
<object id="checkout" type="Shop.Conversion.Checkout, Shop">
  <property name="Shipping" value="12.50 EUR" />
  <property name="Timeout" value="30s" />
  <property name="ClosedOn" value="Saturday,Sunday" />
</object>
```
<!-- endsnippet -->

This happens to values in XML, to [`${…}`](settings.md) and in [expressions](expressions.md). The text of `[Value]` is an expression, unless it has a `${…}`, so a text there needs quotes of its own: `[Value("'30s'")]`. A `[Configuration]` class sets real values, so nothing is converted there.

When the text does not fit, the creation of the object fails with an `ObjectCreationException` that names the property and the type it needs.

## A class that you do not own

You cannot put `[TypeConverter]` on it. Register the converter before the container starts:

<!-- snippet: type-conversion-register title="Program.cs" -->
```csharp title="Program.cs"
TypeConverterRegistry.RegisterConverter(typeof(Weight), new WeightConverter());
```
<!-- endsnippet -->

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

[Converters and variable sources](../../3.x/object-wrapper-and-type-conversion.md) has all of them.

:::caution[Numbers and dates depend on the culture]
The culture of the thread is tried first, then the invariant one. `02/03/2026` is February or March, depending on the server. Write dates as `2026-03-02`, and numbers with a point. Only a culture with another calendar, such as Thai or Persian, reads this date as another year.
:::
