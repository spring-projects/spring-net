---
title: Add an aspect
description: Run your code around methods that know nothing of it, with an attribute, an interceptor and automatic proxies.
---

An aspect is code that runs around the methods of other objects. You write it once, say which methods it is for, and the container puts it around them. The example measures how long methods take.

```sh
dotnet add package Spring.Aop
```

## Write the aspect

An interceptor receives each call. An attribute of your own marks the methods:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AspectTests.cs#aspects-interceptor{14}[Timing.cs]

The service has the attribute, and no other trace of the aspect:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AspectTests.cs#aspects-service{9}[Orders.cs]

## Switch it on

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AspectTests.cs#aspects-configuration[AspectConfiguration.cs]

:::

:::tab[XML]

`<aop:advisor>` says what to do and where. `<aop:config>` applies it to all objects of the container:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/aspect.xml#aspects-xml[objects.xml]

:::

::::

## Run it

Start the container as in the [quick start](../start/quick-start.md), and call the service:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/AspectTests.cs#aspects-program[Program.cs]

```text
Order placed
Place took 0 ms
No open orders
```

`GetObject` returned a *proxy*: an object that implements `IOrderService`, runs the interceptor, and calls your `OrderService`. `List` has no attribute, so nothing runs around it.

## The words

| Word | Meaning | Here |
|---|---|---|
| Advice | [What to do](advice.md) | `TimingInterceptor` |
| Pointcut | [For which methods](pointcuts.md) | Each one with `[Timed]` |
| Advisor | An advice with its pointcut | `TimingAdvisor` |
| Proxy | [What callers get](proxies.md) instead of your object | The result of `GetObject` |

## What to know before you use it

- **Ask for the interface.** `GetObject<OrderService>()` fails, because the proxy is not an `OrderService`.
- **Only calls through the proxy count.** A method that calls another one of its own class doesn't pass the interceptor. [How proxies work](proxies.md) has the ways out.
- **Only objects of the container get a proxy**, not those you create with `new`.
- **An async method** has ended for your interceptor when it returns its `Task`. [Advice types](advice.md#async-methods) shows how to wait for the work.

## Aspects that exist already

| To | Use |
|---|---|
| Open and commit transactions | [`[Transaction]`](../data/transactions.md) |
| Keep results | [`[CacheResult]`](caching.md) |
| Try again, or translate exceptions | [`RetryAdvice`, `ExceptionHandlerAdvice`](retry-and-exceptions.md) |
| Log calls, check arguments | [`SimpleLoggingAdvice`, `[Validated]`](logging-and-validation.md) |

[Aspects step by step](../guides/aspects-step-by-step.md) builds a larger example.
