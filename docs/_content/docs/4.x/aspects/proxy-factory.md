---
title: Create a proxy by hand
description: Put aspects around a single object with ProxyFactory or ProxyFactoryObject, and exchange the object behind the proxy.
---

[`ProxyFactory`](api:Spring.Aop.Framework.ProxyFactory) puts aspects around an object without a container. It is the way for tests, and for objects that you create yourself. For the objects of a container, [automatic proxies](auto-proxy.md) need less code.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-code

`AddAdvice` applies to all methods. `AddAdvisor` takes an advisor with a [pointcut](pointcuts.md). What is added first is outermost, whatever its `Order`.

Cast to the interface, not to `PriceList`. The rules of [How proxies work](proxies.md) hold here too, and `ProxyTargetType` and `ExposeProxy` are properties of the factory.

## Without an object behind it

An interceptor can answer all calls itself, such as for a client of a remote service:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-no-target

If the interceptor calls `Proceed()`, it gets a `NotSupportedException`.

## In the container

[`ProxyFactoryObject`](api:Spring.Aop.Framework.ProxyFactoryObject) describes the proxy of one object. Everyone who asks for `PriceList` gets the proxy:

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-object[PriceConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/proxy-factory.xml#proxy-factory-object-xml[objects.xml]

:::

::::

`InterceptorNames` are names of advice or advisors in the container, the outermost first. With `TargetName` instead of `Target`, the object behind the proxy can have a definition of its own. Then ask for the proxy by its name, because both have the interface.

## Exchange the object while the application runs

A *target source* gives the proxy the object for each call, and gets it back when the work of the call has ended, also the [work of an async method](pooling.md#async-methods). `HotSwappableTargetSource`, in `Spring.Aop.Target`, lets you replace the object:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-swap[PriceConfiguration.cs]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-swap-call

Everyone who holds the proxy uses the new price list from the next call on. It must implement the same interface. [Pool objects](pooling.md) shows another target source.

## Change a proxy

Each proxy implements `IAdvised`:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/ProxyFactoryTests.cs#proxy-factory-change

Set `IsFrozen = true` on the factory to forbid it: `AddAdvice` then throws an `AopConfigException`.
