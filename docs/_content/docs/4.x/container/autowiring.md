---
title: Autowire by type
description: Let the container choose the object for a constructor or property by its type, and decide when several fit.
---

Put `[Autowired]` on a constructor, and the container passes the objects whose types fit. If two objects fit, `[Qualifier]` says which one:

<!-- snippet: autowiring-qualifier title="Checkout.cs" {12-13} -->
```csharp title="Checkout.cs" {12-13}
public interface IPayments;

[Component, Qualifier("card")]
public class CardPayments : IPayments;

[Component, Qualifier("invoice")]
public class InvoicePayments : IPayments;

[Component]
public class Checkout
{
    [Autowired]
    public Checkout([Qualifier("invoice")] IPayments payments)
        => Payments = payments;

    public IPayments Payments { get; }
}
```
<!-- endsnippet -->

It also works on properties, fields and methods, private ones included. Prefer a constructor, which must be `public`. The classes above are found by [scanning](scanning.md). Both attributes are in the namespace `Spring.Objects.Factory.Attributes`.

In XML, `[Autowired]` is ignored without an error until you [turn on attributes](xml-configuration.md#turn-on-attributes). Or autowire without attributes:

<!-- snippet: autowiring-xml title="objects.xml" {2,4} -->
```xml title="objects.xml" {2,4}
<object id="card" type="Shop.Autowiring.CardPayments, Shop" />
<object id="invoice" type="Shop.Autowiring.InvoicePayments, Shop" primary="true" />

<object id="checkout" type="Shop.Autowiring.Checkout, Shop" autowire="constructor" />
```
<!-- endsnippet -->

`autowire="byType"` and `autowire="byName"` set properties instead. If nothing fits, the property keeps its value, without an error. If two objects fit, `byType` fails, also when one is `primary`. The rules below are for `[Autowired]` and `autowire="constructor"`.

## When several objects fit

The container decides in this order:

1. `[Qualifier]` keeps the objects with the same qualifier, or with its name. In XML, `autowire-candidate="false"` removes one.
2. `primary="true"` wins. This exists only in XML.
3. The object with the name of the parameter or property wins. Upper and lower case matter.

If that leaves more than one, the start fails with `expected single matching object but found 2`.

`[Qualifier("invoice")]` fits an object that has one of these:

- `[Qualifier("invoice")]` on its class or `[ObjectDef]` method, or `<qualifier value="invoice"/>` in XML.
- No qualifier at all, but the name or alias `invoice`. Upper and lower case matter here, too.

If one object has the qualifier and another one the name, both fit.

In a [configuration class](code-configuration.md), put it on the method:

<!-- snippet: autowiring-qualifier-method title="PaymentConfiguration.cs" {1,4} -->
```csharp title="PaymentConfiguration.cs" {1,4}
[ObjectDef, Qualifier("card")]
public virtual IPayments ByCard() => new CardPayments();

[ObjectDef, Qualifier("invoice")]
public virtual IPayments ByInvoice() => new InvoicePayments();
```
<!-- endsnippet -->

Without it, the class that the method returns can have the qualifier. The method must then return `InvoicePayments`: from `IPayments`, the container doesn't know the class.

Often the name of the property is enough. This one gets the object `Invoice`:

<!-- snippet: autowiring-name title="CheckoutConfiguration.cs" {5-6} -->
```csharp title="CheckoutConfiguration.cs" {5-6}
[Configuration]
[Import(typeof(PaymentConfiguration))] // defines Card() and Invoice()
public class CheckoutConfiguration
{
    [Autowired]
    public IPayments Invoice { get; set; }

    [ObjectDef]
    public virtual Checkout Checkout() => new Checkout(Invoice);
}
```
<!-- endsnippet -->

## All objects of a type

| Type | Gives |
|---|---|
| `IPayments[]`, `IList<IPayments>` | All objects of the type |
| `IDictionary<string, IPayments>` | The same, by name |
| `IEnumerable<T>`, `IReadOnlyList<T>`, `List<T>`, `Func<T>`, `Lazy<T>` | Not supported: the start fails |

If there is no object of the type, the start fails, too. You don't get an empty list.

## Optional dependencies

With `[Autowired(Required = false)]`, a property keeps its value, normally `null`, when nothing fits.

Otherwise the start fails. For a property, the message is `Could not autowire property`, with a `NullReferenceException` inside. It means that no object has the type of the property, or none fits its `[Qualifier]`.
