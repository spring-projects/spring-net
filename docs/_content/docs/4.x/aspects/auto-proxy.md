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

## Transactions and other aspects

A retry belongs outside of a [transaction](../data/transactions.md): each attempt then has one of its own, and what a failed attempt wrote is rolled back. The advisor of the transactions has no order, so any `Order` puts the retry outside:

::::tabs[Configuration]

:::tab[Code]

Let the `DefaultAdvisorAutoProxyCreator` apply the transactions too: define their advisor [without XML](../data/transactions.md#without-xml). Then add the retry:

<!-- snippet: auto-proxy-retry-transaction title="ShopConfiguration.cs" {9-10} -->
```csharp title="ShopConfiguration.cs" {9-10}
[ObjectDef]
public virtual RetryAdvice Retry() => new()
{
    RetryExpression = "on exception name TimeoutException retry 3x delay 100ms"
};

// Outside of the transaction, whose advisor has no order.
[ObjectDef]
public virtual DefaultPointcutAdvisor RetryAdvisor()
    => new(new AttributeMatchMethodPointcut(typeof(TransactionAttribute)), Retry()) { Order = 1 };
```
<!-- endsnippet -->

:::

:::tab[XML]

`<aop:config>` and `<tx:attribute-driven>` use the same creator, so the order counts between them:

<!-- snippet: auto-proxy-retry-transaction-xml title="objects.xml" {15} -->
```xml title="objects.xml" {15}
<objects xmlns="http://www.springframework.net"
         xmlns:aop="http://www.springframework.net/aop"
         xmlns:tx="http://www.springframework.net/tx">

  <object id="retry" type="Spring.Aspects.RetryAdvice, Spring.Aop">
    <property name="RetryExpression" value="on exception name TimeoutException retry 3x delay 100ms" />
  </object>

  <object id="transactional" type="Spring.Aop.Support.AttributeMatchMethodPointcut, Spring.Aop">
    <property name="Attribute" value="Spring.Transaction.Interceptor.TransactionAttribute, Spring.Data" />
  </object>

  <!-- Outside of the transaction, which has no order. -->
  <aop:config>
    <aop:advisor pointcut-ref="transactional" advice-ref="retry" order="1" />
  </aop:config>

  <tx:attribute-driven transaction-manager="transactionManager" />

</objects>
```
<!-- endsnippet -->

:::

::::

:::danger[Don't put another creator beside `<tx:attribute-driven>`]
This element has a creator of its own. With a `DefaultAdvisorAutoProxyCreator` beside it, the object gets two proxies, and `Order` doesn't count between them. The retry can then run inside of the transaction, which commits what the failed attempts wrote. There is no error.
:::

## Limits

- **An interceptor must not need an object that it applies to.** What happens depends on the creator:
  - `DefaultAdvisorAutoProxyCreator` creates the advisors first, with everything they need. That object gets no aspects at all, transactions included, and there is no error.
  - With `ObjectNameAutoProxyCreator`, the interceptor gets the object without its aspects, or the container doesn't start (`ObjectCurrentlyInCreationException`). The order of the definitions decides.
  - With `<aop:config>`, the interceptor gets the proxy. Each call it makes to that object runs the interceptor again, without end.
- **Two creators can wrap an object twice.** With an interface that works. A class without one gets a proxy that can't be cast to the class any more. Use one creator for it, or give it an interface.
- **Objects that are not in the container** get no proxy. [Create one by hand](proxy-factory.md).
- **A class with an interface** is reached by its interface only. `ProxyTargetType = true` on the creator changes that; [How proxies work](proxies.md) has the consequences.
