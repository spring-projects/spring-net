---
title: Choose which methods an aspect applies to
description: Select methods by attribute, class, name or argument values, and combine the rules.
---

A pointcut selects the methods. Use an attribute of your own where you can: readers of the method see that something happens there, and a rename breaks nothing.

Each sample makes an advisor, which is a pointcut together with its advice. Return it from an `[ObjectDef]` method, and [`DefaultAdvisorAutoProxyCreator`](auto-proxy.md) applies it.

## By attribute

<!-- snippet: pointcuts-attribute title="PointcutConfiguration.cs" -->
```csharp title="PointcutConfiguration.cs"
[ObjectDef]
public virtual AttributeMatchMethodPointcutAdvisor AuditAdvisor()
    => new(typeof(AuditedAttribute), true, Audit());
```
<!-- endsnippet -->

With `true`, a method that overrides a marked one counts, too. The attribute must be on the method of the class. If it is on the interface, set `CheckInterfaces = true`.

For all methods of the classes that have an attribute:

<!-- snippet: pointcuts-class -->
```csharp
new DefaultPointcutAdvisor(new AttributeMatchingPointcut(typeof(AuditedAttribute)), advice);
```
<!-- endsnippet -->

Here, a class that inherits from a marked one doesn't count, unless you pass `true` as the second argument.

## By name

When you can't change the classes, go by the names of the methods:

<!-- snippet: pointcuts-name -->
```csharp
new NameMatchMethodPointcutAdvisor(advice)
{
    MappedNames = ["Find*", "*Order"],
    TypeFilter = new RootTypeFilter(typeof(IPrices)) // only classes that implement it
};
```
<!-- endsnippet -->

The `*` can be at the start and at the end, not in the middle: `F*d` matches nothing. A property has the methods `get_Total` and `set_Total`. A method that implements an interface explicitly in C#, such as `decimal IPrices.Total()`, matches by its name in the interface: `Total`.

Without the `TypeFilter`, the names count in every class of the container.

A regular expression sees the namespace, the class and the method:

<!-- snippet: pointcuts-regex -->
```csharp
new RegularExpressionMethodPointcutAdvisor(advice)
{
    Pattern = @"^Shop\.PriceAudit\.Prices\.(Change|Remove)$"
};
```
<!-- endsnippet -->

- It matches a part of the text, so write `^` and `$`.
- The class is the one that *declares* the method. A pattern with `DiscountPrices` doesn't find a method that `DiscountPrices` inherits from `Prices`.
- A method that implements an interface explicitly in C# has two names: `Shop.PriceAudit.Prices.Shop.PriceAudit.IPrices.Total` and `Shop.PriceAudit.Prices.Total`. One match is enough. So `^(?!.*IPrices).*Total$` matches it, by the second name.

A rename makes such a rule miss without an error. Test that the aspect runs.

## Combine rules

`Intersection` needs both, `Union` one of them:

<!-- snippet: pointcuts-combination -->
```csharp
new DefaultPointcutAdvisor(
    Pointcuts.Intersection(
        new AttributeMatchingPointcut(typeof(AuditedAttribute)),
        new NameMatchMethodPointcut { MappedName = "Find*" }),
    advice);
```
<!-- endsnippet -->

## Write your own rule

<!-- snippet: pointcuts-own title="DecimalMethodsAdvisor.cs" -->
```csharp title="DecimalMethodsAdvisor.cs"
public class DecimalMethodsAdvisor(IAdvice advice) : StaticMethodMatcherPointcutAdvisor(advice)
{
    public override bool Matches(MethodInfo method, Type targetType)
        => method.ReturnType == typeof(decimal);
}
```
<!-- endsnippet -->

The proxy asks once for each method and remembers the answer. If the rule needs the arguments, it is asked with every call:

<!-- snippet: pointcuts-arguments title="LargeAmountAdvisor.cs" -->
```csharp title="LargeAmountAdvisor.cs"
public class LargeAmountAdvisor(IAdvice advice) : DynamicMethodMatcherPointcutAdvisor(advice)
{
    // Once for each method: leave out what can never match.
    public override bool Matches(MethodInfo method, Type targetType)
        => method.Name == "Change";

    // With each call.
    public override bool Matches(MethodInfo method, Type targetType, object[] args)
        => (decimal) args[1] > 1000;
}
```
<!-- endsnippet -->

## In XML

`<aop:advisor>` takes the pointcut and the advice separately. These are the classes, all in `Spring.Aop.Support`:

| By | Class | Property |
|---|---|---|
| Attribute of the method | `AttributeMatchMethodPointcut` | `Attribute` |
| Name | `NameMatchMethodPointcut` | `MappedNames` |
| Regular expression | `SdkRegularExpressionMethodPointcut` | `Pattern` |

[Add an aspect](index.md#switch-it-on) shows one of them.

A pointcut can only select methods that the proxy can intercept: those of an interface, or `virtual` ones. See [How proxies work](proxies.md).
