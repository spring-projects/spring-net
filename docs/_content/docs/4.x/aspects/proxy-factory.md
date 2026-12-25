---
title: Create a proxy by hand
description: Put aspects around a single object with ProxyFactory or ProxyFactoryObject, and exchange the object behind the proxy.
---

[`ProxyFactory`](api:Spring.Aop.Framework.ProxyFactory) puts aspects around an object without a container. It is the way for tests, and for objects that you create yourself. For the objects of a container, [automatic proxies](auto-proxy.md) need less code.

<!-- snippet: proxy-factory-code -->
```csharp
var factory = new ProxyFactory(new PriceList());
factory.AddAdvice(new DiscountInterceptor());
var prices = (IPriceList) factory.GetProxy();
```
<!-- endsnippet -->

`AddAdvice` applies to all methods. `AddAdvisor` takes an advisor with a [pointcut](pointcuts.md). What is added first is outermost, whatever its `Order`.

Cast to the interface, not to `PriceList`. The rules of [How proxies work](proxies.md) hold here too, and `ProxyTargetType` and `ExposeProxy` are properties of the factory.

## Without an object behind it

An interceptor can answer all calls itself, such as for a client of a remote service:

<!-- snippet: proxy-factory-no-target -->
```csharp
var prices = (IPriceList) ProxyFactory.GetProxy(typeof(IPriceList), new FixedPriceInterceptor());
```
<!-- endsnippet -->

If the interceptor calls `Proceed()`, it gets a `NotSupportedException`.

## In the container

[`ProxyFactoryObject`](api:Spring.Aop.Framework.ProxyFactoryObject) describes the proxy of one object. Everyone who asks for `PriceList` gets the proxy:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: proxy-factory-object title="PriceConfiguration.cs" -->
```csharp title="PriceConfiguration.cs"
using Spring.Aop.Framework;
using Spring.Context.Attributes;

[Configuration]
public class PriceConfiguration
{
    [ObjectDef]
    public virtual DiscountInterceptor Discount() => new();

    [ObjectDef]
    public virtual ProxyFactoryObject PriceList() => new()
    {
        Target = new PriceList(),
        InterceptorNames = ["Discount"]
    };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: proxy-factory-object-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="discount" type="Shop.ProxyFactories.DiscountInterceptor, Shop" />

<object id="priceList" type="Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop">
  <property name="Target">
    <object type="Shop.ProxyFactories.PriceList, Shop" />
  </property>
  <property name="InterceptorNames" value="discount" />
</object>
```
<!-- endsnippet -->

:::

::::

`InterceptorNames` are names of advice or advisors in the container, the outermost first. With `TargetName` instead of `Target`, the object behind the proxy can have a definition of its own. Then ask for the proxy by its name, because both have the interface.

## Exchange the object while the application runs

A *target source* gives the proxy the object for each call. `HotSwappableTargetSource`, in `Spring.Aop.Target`, lets you replace it:

<!-- snippet: proxy-factory-swap title="PriceConfiguration.cs" -->
```csharp title="PriceConfiguration.cs"
[ObjectDef]
public virtual HotSwappableTargetSource Prices() => new(new PriceList(3));

[ObjectDef]
public virtual ProxyFactoryObject PriceList() => new() { TargetSource = Prices() };
```
<!-- endsnippet -->

<!-- snippet: proxy-factory-swap-call -->
```csharp
context.GetObject<HotSwappableTargetSource>().Swap(new PriceList(4));
```
<!-- endsnippet -->

Everyone who holds the proxy uses the new price list from the next call on. It must implement the same interface. [Pool objects](pooling.md) shows another target source.

## Change a proxy

Each proxy implements `IAdvised`:

<!-- snippet: proxy-factory-change -->
```csharp
((IAdvised) prices).AddAdvice(new DiscountInterceptor());
```
<!-- endsnippet -->

Set `IsFrozen = true` on the factory to forbid it: `AddAdvice` then throws an `AopConfigException`.
