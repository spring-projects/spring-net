---
title: Proxy objects automatically
description: Choose the auto-proxy creator, set the order of several aspects, and know which objects get no proxy.
---

An auto-proxy creator is an object of the container that replaces other objects with proxies while they are created. In most applications one [`DefaultAdvisorAutoProxyCreator`](index.md) is enough: it applies every advisor of the container to all objects that have a matching method.

## The creators

| Creator | Which objects | Which aspects |
|---|---|---|
| [`DefaultAdvisorAutoProxyCreator`](api:Spring.Aop.Framework.AutoProxy.DefaultAdvisorAutoProxyCreator) | Those the pointcuts match | All advisors of the container |
| `<aop:config>` | Those the pointcuts match | Its own `<aop:advisor>` elements |
| [`ObjectNameAutoProxyCreator`](api:Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator) | By name | Those you list |
| [`TypeNameAutoProxyCreator`](api:Spring.Aop.Framework.AutoProxy.TypeNameAutoProxyCreator) | By full name of the type | Those you list |
| [`AttributeAutoProxyCreator`](api:Spring.Aop.Framework.AutoProxy.AttributeAutoProxyCreator) | By attribute of the class | Those you list |

The classes are in the namespace `Spring.Aop.Framework.AutoProxy`.

:::caution[`<aop:config>` ignores other advisors]
An advisor that is an `<object>`, or comes from an `[ObjectDef]` method, does nothing without a `DefaultAdvisorAutoProxyCreator`. The same holds for `<tx:attribute-driven>`.
:::

## By name

This needs no pointcut. The advice runs for all methods of the interface:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: auto-proxy-names title="StoreConfiguration.cs" {19-20} -->
```csharp title="StoreConfiguration.cs" {19-20}
using Spring.Aop.Framework.AutoProxy;
using Spring.Context.Attributes;

[Configuration]
public class StoreConfiguration
{
    [ObjectDef]
    public virtual IStore OrderStore() => new OrderStore();

    [ObjectDef]
    public virtual IStore CustomerStore() => new CustomerStore();

    [ObjectDef]
    public virtual NoteInterceptor Note() => new();

    [ObjectDef]
    public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
    {
        ObjectNames = new[] { "*Store" },
        InterceptorNames = ["Note"]
    };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: auto-proxy-names-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="note" type="Shop.AutoProxy.NoteInterceptor, Shop">
  <constructor-arg value="called" />
</object>

<object type="Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator, Spring.Aop">
  <property name="ObjectNames">
    <list>
      <value>*Store</value>
    </list>
  </property>
  <property name="InterceptorNames" value="note" />
</object>
```
<!-- endsnippet -->

:::

::::

A `*` can be at the start and at the end of a name. `InterceptorNames` takes names of advice and of advisors; with an advisor, its pointcut counts as well.

## Order

When several advisors match a method, the one with the lowest `Order` is outermost: it starts first and ends last.

<!-- snippet: auto-proxy-order -->
```csharp
[ObjectDef]
public virtual DefaultPointcutAdvisor Outer() => new(new NoteInterceptor("outer")) { Order = 1 };
```
<!-- endsnippet -->

In XML, `<aop:advisor>` has the attribute `order`. An advisor without an order comes last. In `InterceptorNames`, the first name is outermost.

## Limits

- **An interceptor must not need an object that it applies to.** What happens depends on the creator:
  - `DefaultAdvisorAutoProxyCreator` creates the advisors first, with everything they need. That object gets no aspects at all, transactions included, and there is no error.
  - With `ObjectNameAutoProxyCreator`, the interceptor gets the object without its aspects, or the container doesn't start (`ObjectCurrentlyInCreationException`). The order of the definitions decides.
  - With `<aop:config>`, the interceptor gets the proxy. Each call it makes to that object runs the interceptor again, without end.
- **Two creators can wrap an object twice.** With an interface that works. A class without one gets a proxy that can't be cast to the class any more. Use one creator for it, or give it an interface.
- **Objects that are not in the container** get no proxy. [Create one by hand](proxy-factory.md).
- **A class with an interface** is reached by its interface only. `ProxyTargetType = true` on the creator changes that; [How proxies work](proxies.md) has the consequences.
