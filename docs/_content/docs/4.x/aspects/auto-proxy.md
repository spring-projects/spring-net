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

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AutoProxyTests.cs#auto-proxy-names{19-20}[StoreConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/auto-proxy.xml#auto-proxy-names-xml[objects.xml]

:::

::::

A `*` can be at the start and at the end of a name. `InterceptorNames` takes names of advice and of advisors; with an advisor, its pointcut counts as well.

## Order

When several advisors match a method, the one with the lowest `Order` is outermost: it starts first and ends last.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AutoProxyTests.cs#auto-proxy-order

In XML, `<aop:advisor>` has the attribute `order`. An advisor without an order comes last. In `InterceptorNames`, the first name is outermost.

## Transactions and other aspects

A retry belongs outside of a [transaction](../data/transactions.md): each attempt then has one of its own, and what a failed attempt wrote is rolled back. The advisor of the transactions has no order, so any `Order` puts the retry outside:

::::tabs[Configuration]

:::tab[Code]

Let the `DefaultAdvisorAutoProxyCreator` apply the transactions too: define their advisor [without XML](../data/transactions.md#without-xml). Then add the retry:

<<< @/test/Spring/Spring.Documentation.Tests/Data/TransactionsAndAspectsTests.cs#auto-proxy-retry-transaction{9-10}[ShopConfiguration.cs]

:::

:::tab[XML]

`<aop:config>` and `<tx:attribute-driven>` use the same creator, so the order counts between them:

<<< @/test/Spring/Spring.Documentation.Tests/Data/retry-transaction.xml#auto-proxy-retry-transaction-xml{15}[objects.xml]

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
