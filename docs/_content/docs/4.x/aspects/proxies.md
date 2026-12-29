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

On modern .NET, a proxy that implements interfaces also leaves out one that has, or derives from one that has, a `static abstract` member, such as `IParsable<T>`, or an abstract `internal` one: it has nothing to implement the member with. The other interfaces stay. Naming such an interface, in `ProxyInterfaces` or `AddInterface`, is an `AopConfigException`. A proxy that derives from your class does have it: set `ProxyTargetType` to `true`. A class without any other interface gets that kind of proxy by itself.

## Methods with references or spans

No aspect can run around these methods, because an interceptor works with objects:

- a method that returns `ref` or `ref readonly`. Writing to the returned reference changes your object.
- on modern .NET, a method with a parameter of a `ref struct` type, such as `Span<T>` or `ReadOnlySpan<T>`, or one that returns such a type.

The proxy passes such a call straight to your object.

- **If a pointcut matches the method, the call throws a `NotSupportedException`**, every call if the pointcut decides only at the call, as a control flow pointcut does. Creating the proxy works. Change the pointcut, or move the method to a class without aspects.
- **A pooled target doesn't suit a method that returns by reference.** The object [goes back to the pool](pooling.md) when the method returns, while the caller still holds a reference into it.
- **.NET Framework can't call some `ref readonly` methods.** A call of a generic one, or of one that the proxy calls through a generic type, throws a `MissingMethodException`.

## Generic methods with `in` on .NET Framework

.NET Framework can't generate a call to an `in` method or an `init` setter that is generic, or in a generic type. There:

- A proxy that derives from your class treats it like a method that is not virtual: no aspect runs, and with `ProxyTargetType = true` it [runs on an empty object](#without-an-interface-make-methods-virtual).
- A proxy that implements an interface throws a `MissingMethodException` at the call.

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
- Calls before the constructor of your class has finished run without aspects.
- A call of an explicit implementation of an interface reaches your class, but runs without aspects.
- It takes only the methods that the class declares itself. Set `ProxyDeclaredMembersOnly` to `false` for the inherited ones.
- `ProxyInterfaces` has no effect, and setting it logs a warning. For aspects around methods that aren't virtual, use a proxy that implements the interfaces, as an [auto-proxy creator](auto-proxy.md) makes it, in place of this configurer.
- In XML, give constructor arguments by position, not by name and not with `autowire="constructor"`.

## Look behind a proxy

`AopUtils.IsAopProxy(o)` recognizes one, and `AopUtils.GetTargetType(o)` returns your class. Both are in `Spring.Aop.Framework`.

Proxy classes are generated at run time, so Native AOT is not possible.
