---
title: Advice types
description: Write code that runs around, before or after a method, or when it fails, and make it work with async methods.
---

An advice is the code of an aspect. Write an `IMethodInterceptor`, unless one of the three smaller interfaces says exactly what you need:

| Interface | Runs | Can |
|---|---|---|
| [`IMethodInterceptor`](api:AopAlliance.Intercept.IMethodInterceptor) | Around the method | Change arguments and result, skip the call, handle exceptions |
| [`IMethodBeforeAdvice`](api:Spring.Aop.IMethodBeforeAdvice) | Before it | Stop the call with an exception |
| [`IAfterReturningAdvice`](api:Spring.Aop.IAfterReturningAdvice) | After it has returned | See the result, not change it |
| [`IThrowsAdvice`](api:Spring.Aop.IThrowsAdvice) | When it throws | See the exception, or throw another one |

`IMethodInterceptor` is in the namespace `AopAlliance.Intercept`, the others are in `Spring.Aop`.

## Around the method

<!-- snippet: advice-around title="ClosedShopInterceptor.cs" {9,12} -->
```csharp title="ClosedShopInterceptor.cs" {9,12}
using AopAlliance.Intercept;

public class ClosedShopInterceptor(Func<bool> isOpen) : IMethodInterceptor
{
    public object Invoke(IMethodInvocation invocation)
    {
        if (!isOpen())
        {
            return 0m; // the method is not called
        }

        return invocation.Proceed();
    }
}
```
<!-- endsnippet -->

`Proceed()` runs the next advice, and at the end the method. `invocation.Arguments` holds the arguments; assign an element to change one.

The result must fit the method. For a `decimal`, a `string` gives the caller an `InvalidCastException`, and `null` a `NullReferenceException`.

## Before, after and on failure

<!-- snippet: advice-others title="PaymentAdvice.cs" -->
```csharp title="PaymentAdvice.cs"
using System.Reflection;
using Spring.Aop;

public class AskedAdvice : IMethodBeforeAdvice
{
    public void Before(MethodInfo method, object[] args, object target)
        => Console.WriteLine($"asked for {args[0]}");
}

public class PaidAdvice : IAfterReturningAdvice
{
    public void AfterReturning(object returnValue, MethodInfo method, object[] args, object target)
        => Console.WriteLine($"paid {returnValue}");
}

public class FailedAdvice : IThrowsAdvice
{
    public void AfterThrowing(TimeoutException exception)
        => Console.WriteLine("the bank is slow");

    public void AfterThrowing(MethodInfo method, object[] args, object target, Exception exception)
        => Console.WriteLine($"{method.Name} failed: {exception.GetType().Name}");
}
```
<!-- endsnippet -->

A payment that times out prints:

```text
asked for 0
pay 0
the bank is slow
```

`IThrowsAdvice` has no members. The proxy looks for methods with the name `AfterThrowing` that have one of the two parameter lists above, and calls the one with the closest exception type. The caller still gets the exception afterwards. If the class has no such method, the first call fails with an `ArgumentException`.

:::caution[One interface for each class]
When a class implements two of these interfaces, only one of them is used, without an error.
:::

## Async methods

The smaller interfaces know methods that return a `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>`:

- `IMethodBeforeAdvice` runs at the call. Its exception is thrown there, not in the `Task`.
- `IAfterReturningAdvice` runs when the work has succeeded. It gets the task, which is complete then.
- `IThrowsAdvice` runs when the work has failed or was cancelled.

The caller's `Task` ends after the advice, and has the exception if the advice throws one. This advice prints the amount for `Pay` and for `PayAsync`:

<!-- snippet: advice-async-result title="PaidAdvice.cs" {5} -->
```csharp title="PaidAdvice.cs" {5}
public class PaidAdvice : IAfterReturningAdvice
{
    public void AfterReturning(object returnValue, MethodInfo method, object[] args, object target)
    {
        var amount = returnValue is Task<decimal> paid ? paid.Result : returnValue; // Result doesn't wait here
        Console.WriteLine($"paid {amount}");
    }
}
```
<!-- endsnippet -->

An `IMethodInterceptor` has to do this work itself. `Proceed()` returns when the method returns its `Task`, before the work is done. To do something afterwards, attach it to the task:

<!-- snippet: advice-async title="DoneInterceptor.cs" {8} -->
```csharp title="DoneInterceptor.cs" {8}
public class DoneInterceptor : IMethodInterceptor
{
    public object Invoke(IMethodInvocation invocation)
    {
        var result = invocation.Proceed();
        if (result is Task task)
        {
            task.ContinueWith(_ => Report(invocation), TaskContinuationOptions.ExecuteSynchronously);
        }
        else
        {
            Report(invocation);
        }

        return result; // the task itself: the caller awaits it as before
    }

    private static void Report(IMethodInvocation invocation)
        => Console.WriteLine($"{invocation.Method.Name} is done");
}
```
<!-- endsnippet -->

The callback runs when the task fails, too. Look at its parameter to tell the difference. A `ValueTask` is not a `Task`, so this interceptor treats it as done.

What the built-in aspects do is in [Spring aspects and async methods](async.md).

## State and dependencies

One advice object serves all calls from all threads. Keep what belongs to a call in local variables, not in fields.

An advice that is an object of the container gets its dependencies as any other does. It must not need an object that it applies to: see [the limits](auto-proxy.md#limits).
