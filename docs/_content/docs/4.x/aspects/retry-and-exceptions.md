---
title: Retry and translate exceptions
description: Call a method again when it fails, and turn its exceptions into others, with rules in one line of text.
---

[`RetryAdvice`](api:Spring.Aspects.RetryAdvice) calls a method again when it throws a certain exception. [`ExceptionHandlerAdvice`](api:Spring.Aspects.Exceptions.ExceptionHandlerAdvice) logs or replaces exceptions. Both take rules as text, and both work on [async methods](async.md#aspects-that-wait), too.

## Retry

Retry only what can be done twice: after a timeout, you don't know whether the payment went through. A method with `[Transaction]` needs the retry [outside of the transaction](auto-proxy.md#transactions-and-other-aspects).

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: retry-and-exceptions-configuration title="RetryConfiguration.cs" {14} -->
```csharp title="RetryConfiguration.cs" {14}
using Spring.Aop.Framework.AutoProxy;
using Spring.Aspects;
using Spring.Context.Attributes;

[Configuration]
public class RetryConfiguration
{
    [ObjectDef]
    public virtual IBank Bank() => new Bank();

    [ObjectDef]
    public virtual RetryAdvice Retry() => new()
    {
        RetryExpression = "on exception name TimeoutException retry 3x delay 100ms"
    };

    [ObjectDef]
    public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
    {
        ObjectNames = new[] { "Bank" },
        InterceptorNames = ["Retry"]
    };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: retry-and-exceptions-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="bank" type="Shop.Retries.Bank, Shop" />

<object id="retry" type="Spring.Aspects.RetryAdvice, Spring.Aop">
  <property name="RetryExpression"
            value="on exception name TimeoutException retry 3x delay 100ms" />
</object>

<object type="Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator, Spring.Aop">
  <property name="ObjectNames">
    <list>
      <value>bank</value>
    </list>
  </property>
  <property name="InterceptorNames" value="retry" />
</object>
```
<!-- endsnippet -->

:::

::::

`3x` means three calls in all, and `1x` is the least. After the last failure, the caller gets the exception. The thread is blocked while it waits. For an async method, no thread is: the caller gets a `Task` at once, which ends as the last call does.

| Part of the rule | Forms |
|---|---|
| Which exceptions | `on exception name TimeoutException,IOException` |
| Which exceptions | `on exception (#e is T(System.IO.IOException))` |
| How long to wait | `delay 100ms`, `delay 2s` |
| How long to wait | `rate (2 * #n)`: seconds, `#n` is the number of the failure |

:::caution[How names match]
- Write class names without the namespace. With it, the name never matches.
- Base classes don't count: `IOException` misses a `FileNotFoundException`. Use the form with `#e is T(…)`.
- A part of the name is enough: `Timeout` matches `TimeoutException`.
:::

A rule that can't be read, such as `delay 1.5s` or `retry 0x`, stops the start of the container. The `ArgumentException` inside the exception shows the rule.

## Translate exceptions

This logs a timeout and gives the caller an exception of the shop instead:

<!-- snippet: retry-and-exceptions-translation title="BankConfiguration.cs" {8-9,20} -->
```csharp title="BankConfiguration.cs" {8-9,20}
[ObjectDef]
public virtual ExceptionHandlerAdvice BankErrors()
{
    var advice = new ExceptionHandlerAdvice
    {
        ExceptionHandlers = new[]
        {
            "on exception name TimeoutException log 'No answer in ' + #method.Name",
            "on exception name TimeoutException wrap Shop.Retries.PaymentException 'The bank does not answer'"
        }
    };
    advice.ExceptionHandlerDictionary.Add("log", new LogExceptionHandler { LogName = "Shop.Bank", LogLevel = LogLevel.Error });
    return advice;
}

[ObjectDef]
public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
{
    ObjectNames = new[] { "Bank" },
    InterceptorNames = ["BankErrors", "Retry"] // from the outside to the inside
};
```
<!-- endsnippet -->

`ExceptionHandlerAdvice` and `LogExceptionHandler` are in the namespace `Spring.Aspects.Exceptions`, `LogLevel` in `Microsoft.Extensions.Logging`.

In `InterceptorNames`, the outer advice comes first: the translation sees only what is left after the last attempt.

| Action | What the caller gets |
|---|---|
| `log 'text'` | The exception, unless a later rule changes it |
| `wrap Full.Type 'text'` | A new exception with the original inside |
| `replace Full.Type 'text'` | A new exception without it |
| `translate new Full.Type(…)` | The exception that the expression makes |
| `return -1` | The value, which must have the type of the method |
| `swallow` | `null`, `0` or `false` |
| `execute expression` | The same, after the expression ran |

An async method gives all this in its `Task`. The value has the type of the result: for a `Task<int>`, write `return -1`, too.

Apart from `log`, the first rule that matches ends the search. Texts are [expressions](../container/expressions.md) and know `#e`, `#method`, `#args` and `#target`. Without the dictionary entry, `log` writes to the category `LogExceptionHandler` at the level `Trace`.

:::caution[A mistake in an action shows only when an exception arrives]
If `wrap`, `replace`, `translate`, `return` or `execute` fails, an error is logged and the caller gets the original exception. So test each rule, and check:

- The type has its full name, with the namespace.
- For `wrap`, it has a public constructor `(string, Exception)`, and for `replace` one with `(string)`.
- An apostrophe in a text is doubled: `'The bank doesn''t answer'`.
:::

## Without a container

Call `AfterPropertiesSet()` before you use the advice, for example in a [`ProxyFactory`](proxy-factory.md). It reads the rule.
