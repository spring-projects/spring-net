---
title: Choose which methods an aspect applies to
description: Select methods by attribute, class, name or argument values, and combine the rules.
---

A pointcut selects the methods. Use an attribute of your own where you can: readers of the method see that something happens there, and a rename breaks nothing.

Each sample makes an advisor, which is a pointcut together with its advice. Return it from an `[ObjectDef]` method, and [`DefaultAdvisorAutoProxyCreator`](auto-proxy.md) applies it.

## By attribute

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-attribute[PointcutConfiguration.cs]

With `true`, a method that overrides a marked one counts, too. The attribute must be on the method of the class. If it is on the interface, set `CheckInterfaces = true`.

For all methods of the classes that have an attribute:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-class

Here, a class that inherits from a marked one doesn't count, unless you pass `true` as the second argument.

## By name

When you can't change the classes, go by the names of the methods:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-name

The `*` can be at the start and at the end, not in the middle: `F*d` matches nothing. A property has the methods `get_Total` and `set_Total`. A method that implements an interface explicitly, such as `decimal IPrices.Total()` in C#, matches by its name in the interface: `Total`.

Without the `TypeFilter`, the names count in every class of the container.

A regular expression sees the namespace, the class and the method:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-regex

- It matches a part of the text, so write `^` and `$`.
- The class is the one that *declares* the method. A pattern with `DiscountPrices` doesn't find a method that `DiscountPrices` inherits from `Prices`.
- A method that implements an interface explicitly has two names, in C# `Shop.PriceAudit.Prices.Shop.PriceAudit.IPrices.Total` and `Shop.PriceAudit.Prices.Total`. One match is enough. So `^(?!.*IPrices).*Total$` matches it, by the second name.

A rename makes such a rule miss without an error. Test that the aspect runs.

## Combine rules

`Intersection` needs both, `Union` one of them:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-combination

## Write your own rule

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-own[DecimalMethodsAdvisor.cs]

The proxy asks once for each method and remembers the answer. If the rule needs the arguments, it is asked with every call:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/PointcutTests.cs#pointcuts-arguments[LargeAmountAdvisor.cs]

## In XML

`<aop:advisor>` takes the pointcut and the advice separately. These are the classes, all in `Spring.Aop.Support`:

| By | Class | Property |
|---|---|---|
| Attribute of the method | `AttributeMatchMethodPointcut` | `Attribute` |
| Name | `NameMatchMethodPointcut` | `MappedNames` |
| Regular expression | `SdkRegularExpressionMethodPointcut` | `Pattern` |

[Add an aspect](index.md#switch-it-on) shows one of them.

A pointcut can only select methods that the proxy can intercept: those of an interface, or `virtual` ones. See [How proxies work](proxies.md).
