---
title: Choose a lifetime
description: One object for all, or a new one each time - and how a singleton gets a new object whenever it needs one.
---

An object is a singleton unless you say otherwise: the container creates it at the start, gives the same one to everybody, and disposes it at the end.

| Lifetime | Created | Disposed by the container |
|---|---|---|
| Singleton | Once, at the start | Yes |
| Lazy singleton | Once, when something needs it | Yes |
| Prototype | Each time something asks for it | **No** |

::::tabs[Choose a lifetime]

:::tab[Code]

<!-- snippet: lifetimes-code title="BasketConfiguration.cs" {4,7,10} -->
```csharp title="BasketConfiguration.cs" {4,7,10}
[Configuration]
public class BasketConfiguration
{
    [ObjectDef] // a singleton
    public virtual PriceList PriceList() => new PriceList();

    [ObjectDef, Scope(ObjectScope.Prototype)]
    public virtual Basket Basket() => new Basket();

    [ObjectDef, Lazy]
    public virtual TaxTable TaxTable() => new TaxTable();
}
```
<!-- endsnippet -->

`[Scope]` and `[Lazy]` are in the namespace `Spring.Context.Attributes`, `ObjectScope` in `Spring.Objects.Factory.Support`. Both attributes work the same on a class with `[Component]`.

:::

:::tab[XML]

<!-- snippet: lifetimes-xml title="objects.xml" {2,3} -->
```xml title="objects.xml" {2,3}
<object id="priceList" type="Shop.Baskets.PriceList, Shop" />
<object id="basket" type="Shop.Baskets.Basket, Shop" singleton="false" />
<object id="taxTable" type="Shop.Baskets.TaxTable, Shop" lazy-init="true" />
```
<!-- endsnippet -->

:::

::::

All threads share a singleton, and the container doesn't lock it. Keep nothing in its fields that belongs to one customer or one call.

A lazy object is created at the start after all if a singleton needs it.

Who asks for a prototype has to dispose it.

## A new object each time

:::caution[A prototype in a constructor is created once]
A singleton that gets a prototype through its constructor or a property keeps that one object as long as it lives.
:::

Pass a way to create it instead:

::::tabs[A new object each time]

:::tab[Code]

Ask for a function:

<!-- snippet: lifetimes-func-class title="Checkout.cs" {1} -->
```csharp title="Checkout.cs" {1}
public class Checkout(Func<Basket> newBasket)
{
    public Basket Start() => newBasket();
}
```
<!-- endsnippet -->

Pass the method itself, without `()`:

<!-- snippet: lifetimes-func title="BasketConfiguration.cs" -->
```csharp title="BasketConfiguration.cs"
[ObjectDef]
public virtual Checkout Checkout() => new Checkout(Basket);
```
<!-- endsnippet -->

:::

:::tab[XML]

Declare an abstract method that returns the object:

<!-- snippet: lifetimes-lookup-class title="XmlCheckout.cs" {3} -->
```csharp title="XmlCheckout.cs" {3}
public abstract class XmlCheckout
{
    protected abstract Basket NewBasket();

    public Basket Start() => NewBasket();
}
```
<!-- endsnippet -->

The container implements it:

<!-- snippet: lifetimes-lookup title="objects.xml" {2} -->
```xml title="objects.xml" {2}
<object id="checkout" type="Shop.Baskets.XmlCheckout, Shop">
  <lookup-method name="NewBasket" object="basket" />
</object>
```
<!-- endsnippet -->

The method may also be `virtual`. It must be `public` or `protected`.

:::

::::

## Web requests and sessions

`ObjectScope.Request` and `ObjectScope.Session` work in [web applications on .NET Framework](../../3.x/web-framework/object-scopes.md). Everywhere else, ASP.NET Core included, such an object is a singleton: all users share it, and there is no error.
