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

<!-- snippet: aspects-interceptor title="Timing.cs" {14} -->
```csharp title="Timing.cs" {14}
using System.Diagnostics;
using AopAlliance.Intercept;

[AttributeUsage(AttributeTargets.Method)]
public class TimedAttribute : Attribute;

public class TimingInterceptor : IMethodInterceptor
{
    public object Invoke(IMethodInvocation invocation)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            return invocation.Proceed(); // calls the method
        }
        finally
        {
            Console.WriteLine($"{invocation.Method.Name} took {watch.ElapsedMilliseconds} ms");
        }
    }
}
```
<!-- endsnippet -->

The service has the attribute, and no other trace of the aspect:

<!-- snippet: aspects-service title="Orders.cs" {9} -->
```csharp title="Orders.cs" {9}
public interface IOrderService
{
    void Place();
    void List();
}

public class OrderService : IOrderService
{
    [Timed]
    public void Place() => Console.WriteLine("Order placed");

    public void List() => Console.WriteLine("No open orders");
}
```
<!-- endsnippet -->

## Switch it on

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: aspects-configuration title="AspectConfiguration.cs" -->
```csharp title="AspectConfiguration.cs"
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Support;
using Spring.Context.Attributes;

[Configuration]
public class AspectConfiguration
{
    [ObjectDef]
    public virtual IOrderService OrderService() => new OrderService();

    // What to do, and where: on each method with [Timed].
    [ObjectDef]
    public virtual AttributeMatchMethodPointcutAdvisor TimingAdvisor()
        => new(typeof(TimedAttribute), true, new TimingInterceptor());

    // Applies all advisors of the container to all its objects.
    [ObjectDef]
    public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
}
```
<!-- endsnippet -->

:::

:::tab[XML]

`<aop:advisor>` says what to do and where. `<aop:config>` applies it to all objects of the container:

<!-- snippet: aspects-xml title="objects.xml" -->
```xml title="objects.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:aop="http://www.springframework.net/aop">

  <object id="orderService" type="Shop.Aspects.OrderService, Shop" />

  <object id="timing" type="Shop.Aspects.TimingInterceptor, Shop" />

  <object id="timedMethods" type="Spring.Aop.Support.AttributeMatchMethodPointcut, Spring.Aop">
    <property name="Attribute" value="Shop.Aspects.TimedAttribute, Shop" />
  </object>

  <aop:config>
    <aop:advisor pointcut-ref="timedMethods" advice-ref="timing" />
  </aop:config>

</objects>
```
<!-- endsnippet -->

:::

::::

## Run it

Start the container as in the [quick start](../start/quick-start.md), and call the service:

<!-- snippet: aspects-program title="Program.cs" -->
```csharp title="Program.cs"
var orders = context.GetObject<IOrderService>();
orders.Place();
orders.List();
```
<!-- endsnippet -->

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
- **An async method** has ended for the aspect when it returns its `Task`. [Advice types](advice.md#async-methods) shows how to wait for the work.

## Aspects that exist already

| To | Use |
|---|---|
| Open and commit transactions | [`[Transaction]`](../../3.x/transactions/declarative-transactions.md) |
| Keep results | [`[CacheResult]`](caching.md) |
| Try again, or translate exceptions | [`RetryAdvice`, `ExceptionHandlerAdvice`](retry-and-exceptions.md) |
| Log calls, check arguments | [`SimpleLoggingAdvice`, `[Validated]`](logging-and-validation.md) |

[Aspects step by step](../../3.x/aop-quickstart.md) builds a larger example.
