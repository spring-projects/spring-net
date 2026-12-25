---
title: Inject dependencies
description: Pass objects and values to constructors and properties, in code and in XML, and read the errors.
---

Let a class ask for what it needs in its constructor, and let the configuration pass it:

<!-- snippet: injection-class title="ReceiptPrinter.cs" {1} -->
```csharp title="ReceiptPrinter.cs" {1}
public class ReceiptPrinter(IClock clock, int width)
{
    public string Footer { get; set; } = "";

    public string Print(string text) => $"{clock.Now()} {text.PadRight(width)} {Footer}";
}
```
<!-- endsnippet -->

::::tabs[Inject dependencies]

:::tab[Code]

<!-- snippet: injection-code title="ReceiptConfiguration.cs" {9} -->
```csharp title="ReceiptConfiguration.cs" {9}
[Configuration]
public class ReceiptConfiguration
{
    [ObjectDef]
    public virtual IClock Clock() => new ShopClock();

    [ObjectDef]
    public virtual ReceiptPrinter Printer()
        => new ReceiptPrinter(Clock(), width: 8) { Footer = "Thank you" };
}
```
<!-- endsnippet -->

You call the constructor yourself, so the compiler checks it.

:::

:::tab[XML]

<!-- snippet: injection-xml title="objects.xml" {6-8} -->
```xml title="objects.xml" {6-8}
<objects xmlns="http://www.springframework.net">

  <object id="clock" type="Shop.Receipts.ShopClock, Shop" />

  <object id="printer" type="Shop.Receipts.ReceiptPrinter, Shop">
    <constructor-arg name="clock" ref="clock" />
    <constructor-arg name="width" value="8" />
    <property name="Footer" value="Thank you" />
  </object>

</objects>
```
<!-- endsnippet -->

`ref` is the name of another object. `value` is text, which the container [converts](type-conversion.md) to the type of the parameter. For lists and nested objects, see [Set collections](collections-and-values.md).

:::

::::

The class itself knows nothing of the container, so a test can create it with `new`. If you prefer not to write each connection down, let the container [autowire](autowiring.md) them by type.

## Constructor or property

| Use | For |
|---|---|
| Constructor | What the object can't work without. It is complete once it exists |
| Property | An option with a default value |

In XML, a property may have a private `set` or an `init`. Without either, the start fails. Upper and lower case of its name don't matter.

:::caution[`required` is not checked in XML]
A `required` property of C# that the XML leaves out stays `null`, without an error. Use the constructor, or have the container check it:

- `[Required]` from `Spring.Objects.Factory.Attributes` on the property, with [`<context:attribute-config/>`](xml-configuration.md#turn-on-attributes) in the XML. It needs a public `set` or `init`: a property with a `private set` isn't checked.
- `dependency-check="objects"` on the `<object>`, for all its properties that aren't simple values.
:::

## How XML finds the constructor

Give `name`, the name of the parameter. Then the order doesn't matter, and the container can't pick the wrong constructor. You can leave it out if the class has only one constructor with one parameter. Without a name, the container goes by type and order: for `Label(int number)` and `Label(string text)`, a `value="5"` goes to the `string`.

Write every parameter, also one that has a default value in C#. The container doesn't use those defaults.

`index` and `type` also select a parameter. [XML: objects](../../3.x/spring-objects-xsd.md) has them.

## Two objects that need each other

This can't work with constructors: neither can be first. XML fails with an `ObjectCurrentlyInCreationException`. In code, the two methods call each other until the process ends with a stack overflow.

Move what both need into a third class. In XML, two singletons can also get each other through properties.

## When the start fails

| Message | Cause |
|---|---|
| `Ambiguous constructor argument types` | A `<constructor-arg>` is missing, or its name is misspelt |
| `Cannot instantiate a class that does not have a no-argument constructor` | There is no `<constructor-arg>` at all, or a [scanned class](scanning.md) has no `[Autowired]` on its constructor |
| `Can't resolve reference to object 'clok'` | No object has the name in `ref` |
| `node cannot be resolved` | The class has no property of this name |
