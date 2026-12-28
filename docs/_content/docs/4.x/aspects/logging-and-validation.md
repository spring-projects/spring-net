---
title: Log calls and validate arguments
description: Two ready-made aspects, one that logs the calls of a method and one that checks its arguments.
---

[`SimpleLoggingAdvice`](api:Spring.Aspects.Logging.SimpleLoggingAdvice) logs calls, and `[Validated]` checks an argument before the method runs. Neither needs a change in the body of the method.

## Log calls

<!-- snippet: logging-and-validation-log title="CallLoggingConfiguration.cs" {15-18} -->
```csharp title="CallLoggingConfiguration.cs" {15-18}
using Microsoft.Extensions.Logging;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aspects.Logging;
using Spring.Context.Attributes;

[Configuration]
public class CallLoggingConfiguration
{
    [ObjectDef]
    public virtual IOrders Orders() => new Orders();

    [ObjectDef]
    public virtual SimpleLoggingAdvice CallLog() => new(useDynamicLogger: true)
    {
        LogLevel = LogLevel.Debug,
        LogMethodArguments = true,
        LogReturnValue = true,
        LogExecutionTime = true
    };

    [ObjectDef]
    public virtual ObjectNameAutoProxyCreator AutoProxy() => new()
    {
        ObjectNames = new[] { "Orders" },
        InterceptorNames = ["CallLog"]
    };
}
```
<!-- endsnippet -->

A call of `Total(7, "EUR")` writes:

```text
Entering Total, id=7; currency=EUR
Exiting Total, return=12.5, 0.02 ms
```

An exception is logged and passed on. With `useDynamicLogger`, the category is the class of the object, here `Orders`. The level is `Trace` unless you set it. Nothing appears until you give Spring.NET a [logger factory](../container/logging.md).

For a method that returns a `Task` or a `ValueTask`, [the advice waits](async.md#aspects-that-wait). It logs the exit when the work has ended, with the result and the time that the work took. A `Task` that fails or is cancelled is logged as an exception.

:::caution[Look at what you log]
The log contains all arguments, passwords too, and with `LogReturnValue` the result.
:::

## Validate arguments

Name a validator of the container on the parameter, in the class and not in the interface:

<!-- snippet: logging-and-validation-attribute title="Orders.cs" -->
```csharp title="Orders.cs"
public void Place([Validated("OrderValidator")] Order order)
```
<!-- endsnippet -->

<!-- snippet: logging-and-validation-validator title="OrderConfiguration.cs" -->
```csharp title="OrderConfiguration.cs"
[ObjectDef]
public virtual IValidator OrderValidator() => new ConditionValidator("Amount > 0", null)
{
    Actions = [new ErrorMessageAction("order.amount", "order")]
};

[ObjectDef]
public virtual ParameterValidationAdvisor ArgumentValidation() => new();

[ObjectDef]
public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
```
<!-- endsnippet -->

`ConditionValidator` is in the namespace `Spring.Validation`, `ErrorMessageAction` in `Spring.Validation.Actions`, and `ParameterValidationAdvisor` in `Spring.Aspects.Validation`.

If the amount is 0, the caller gets a `ValidationException`, and the method doesn't run. `ValidationErrors.GetErrors("order")` of the exception has the messages. An async method throws it at the call, not in the `Task`.

- **A validator without a message stops nothing.** The aspect looks at the messages only.
- **An argument that is `null`** gives a `NullValueInNestedPathException`.

[Validate objects](../container/validation.md) shows how to write validators.
