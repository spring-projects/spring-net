---
title: How proxies work, and their limits
description: Why you ask for the interface, which methods an aspect can reach, and what happens when a class calls itself.
---

Callers don't get your object, but a proxy: an object of a generated class that runs the aspects and then calls yours. What an aspect can reach depends on the kind of proxy.

```mermaid title="A call through a proxy"
flowchart LR
  accDescr: The caller calls the proxy, the proxy runs the interceptors, and the last one calls your object.
  A[Caller] --> B[Proxy] --> C[Interceptors] --> D[Your object]
```

| Your class | The proxy | Aspects reach |
|---|---|---|
| Has an interface | Implements the same interfaces | All methods of the interfaces |
| Has none, or `ProxyTargetType` is `true` | Derives from your class | `virtual` methods, and those of its interfaces when called through the interface |

Prefer the first kind.

## Ask for the interface

The first kind of proxy is not an instance of your class:

| Call | Result |
|---|---|
| `GetObject<IStock>()` | The proxy |
| `GetObject<Stock>()` | `NoSuchObjectDefinitionException` |
| `GetObject<Stock>("Stock")` | `ObjectNotOfRequiredTypeException` |
| `Stock()` in a [configuration class](../container/code-configuration.md), if the method returns `Stock` | `InvalidCastException`. Let it return `IStock` |

Any interface has this effect, `IDisposable` too. If a class has no better one, set `ProxyTargetType = true` on the [auto-proxy creator](auto-proxy.md), or `proxy-target-type="true"` on `<aop:config>`.

## Without an interface, make methods virtual

<!-- snippet: proxies-virtual title="Till.cs" -->
```csharp title="Till.cs"
public class Till(List<string> receipts)
{
    public virtual void Open() => receipts.Add("opened");

    public int Receipts() => receipts.Count; // not virtual
}
```
<!-- endsnippet -->

:::danger[A method that is not virtual runs on an empty object]
The proxy derives from `Till`, but no constructor of `Till` has run for it. `Receipts()` is not passed on, finds no list, and throws a `NullReferenceException`.
:::

A `sealed` or `internal` class can't have such a proxy: `AopConfigException`. An `internal` class with a public interface works.

An interface must be `public`, too. The proxy leaves out an `internal` one without an error, and `GetObject<IStock>()` then finds nothing.

## Calls to self

The proxy is around the object, not inside it. A method that calls another one of its class doesn't pass the aspect:

<!-- snippet: proxies-self title="Stock.cs" {6} -->
```csharp title="Stock.cs" {6}
public class Stock : IStock
{
    public void Remove(string product)
    {
        Console.WriteLine($"{product} removed");
        Count(); // an ordinary call: no aspect
    }

    public void Count() => Console.WriteLine("counted");
}
```
<!-- endsnippet -->

This affects `[Transaction]`, `[CacheResult]` and every other aspect. Move the second method to a class of its own, and inject that. If you can't, set `ExposeProxy = true` on the creator, and call through the proxy:

<!-- snippet: proxies-expose title="ExposedStock.cs" {6} -->
```csharp title="ExposedStock.cs" {6}
public class ExposedStock : IStock
{
    public void Remove(string product)
    {
        Console.WriteLine($"{product} removed");
        ((IStock) Spring.Aop.Framework.AopContext.CurrentProxy).Count();
    }

    public void Count() => Console.WriteLine("counted");
}
```
<!-- endsnippet -->

`CurrentProxy` belongs to the thread, so read it before the first `await`. Without `ExposeProxy` it throws an `AopConfigException`.

## Make the object its own proxy

[`InheritanceBasedAopConfigurer`](api:Spring.Aop.Framework.AutoProxy.InheritanceBasedAopConfigurer) has the container create the derived class *instead of* yours. Calls to self pass the aspect, and methods that are not virtual work as usual, without aspects:

<!-- snippet: proxies-inheritance title="objects.xml" -->
```xml title="objects.xml"
<object type="Spring.Aop.Framework.AutoProxy.InheritanceBasedAopConfigurer, Spring.Aop">
  <property name="ObjectNames">
    <list>
      <value>*Desk</value>
    </list>
  </property>
  <property name="InterceptorNames" value="note" />
</object>
```
<!-- endsnippet -->

- It works for objects from XML, and for [scanned](../container/scanning.md) classes whose constructor has no parameters. With an `[ObjectDef]` method, the container doesn't start.
- It takes only the methods that the class declares itself. Set `ProxyDeclaredMembersOnly` to `false` for the inherited ones.
- In XML, give constructor arguments by position, not by name and not with `autowire="constructor"`.

## Look behind a proxy

`AopUtils.IsAopProxy(o)` recognizes one, and `AopUtils.GetTargetType(o)` returns your class. Both are in `Spring.Aop.Framework`.

Proxy classes are generated at run time, so Native AOT is not possible.
