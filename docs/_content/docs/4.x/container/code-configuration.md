---
title: Configure in code
description: Describe objects in a C# class with [Configuration], and the rules such a class has to follow.
---

Write a class with `[Configuration]`, and in it a method with `[ObjectDef]` for each object:

<!-- snippet: code-configuration-class title="PaymentConfiguration.cs" {4,8,12} -->
```csharp title="PaymentConfiguration.cs" {4,8,12}
[Configuration]
public class PaymentConfiguration
{
    [ObjectDef]
    public virtual IPaymentGateway Gateway()
        => new TestGateway();

    [ObjectDef]
    public virtual PaymentService Payments()
        => new PaymentService(Gateway());

    [ObjectDef]
    public virtual RefundService Refunds()
        => new RefundService(Gateway());
}
```
<!-- endsnippet -->

The name of the method is the name of the object, such as `Payments`.

Both services get the same gateway, although `Gateway()` is called twice. The container overrides the method: the first call creates the object, and every other call returns that one.

:::caution[Lazy objects and several threads]
While one thread creates a `[Lazy]` singleton, a second thread that calls its method gets another object. Leave out `[Lazy]` if a prototype or a function calls the method later.
:::

[Start a container](index.md) shows how to run it. Both attributes are in the namespace `Spring.Context.Attributes`.

## Rules

| Rule | If you break it |
|---|---|
| The class is `public` and not `sealed`, and has a constructor without parameters | The start fails |
| The method is `public virtual`, not `static`, and has no parameters | The start fails |
| `[ObjectDef]` isn't on a `protected` or `private` method | The method is ignored, without an error |
| The method doesn't return `null` | The start fails |
| Names of methods are unique, across all configuration classes | One of the objects is missing, without an error |
| Methods don't call each other in a circle | The process ends with a stack overflow |

## Split it into classes

`[Import]` adds another configuration class. To use an object of that class, declare a property with `[Autowired]`:

<!-- snippet: code-configuration-import title="CheckoutConfiguration.cs" {2,6} -->
```csharp title="CheckoutConfiguration.cs" {2,6}
[Configuration]
[Import(typeof(PaymentConfiguration))]
public class CheckoutConfiguration
{
    // An object of the other class.
    [Autowired]
    public IPaymentGateway Gateway { get; set; }

    [ObjectDef]
    public virtual Checkout Checkout() => new Checkout(Gateway);
}
```
<!-- endsnippet -->

The container sets the property before it calls the methods, except in a class that also creates a [post-processor](extend.md), such as an [auto-proxy creator](../aspects/auto-proxy.md). There it stays `null`, without an error, so give those a class of their own. If several objects have this type, [the name of the property decides](autowiring.md).

The imported class needs `[Configuration]`, too. Without it, the container returns broken objects and shows no error.

Instead of `[Import]`, you can also [register](index.md) each class, or [scan](scanning.md) for them. `[ImportResource]` adds [an XML file](../start/code-or-xml.md#mix-them).

## Options of an object

| Attribute on the method | Meaning |
|---|---|
| `[ObjectDef(Names = "bank,cardGateway")]` | Two more names for the object. Write no space after the comma |
| `[ObjectDef(InitMethod = "Open", DestroyMethod = "Close")]` | [Methods to call](startup-and-shutdown.md) at the start and at the end |
| `[Scope(ObjectScope.Prototype)]` | [A new object](lifetimes.md) for each request |
| `[Lazy]` | Not created until something asks for it |
| `[DependsOn("Database")]` | Creates the object `Database` first |

## Inside a method

It is C#. Use an `if`, call a [factory](factories.md), or [read a setting](settings.md). The method runs once for a singleton. When it throws, the start fails.

Don't make it `async`: the object would be the `Task`, and nobody waits for it.

## The type it returns

Return the type under which others look for the object. Until the object exists, the container knows only the return type of the method. So for a lazy object or a prototype, `GetObject<TestGateway>()` finds nothing when the method returns `IPaymentGateway`.
