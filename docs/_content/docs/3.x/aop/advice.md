---
title: "Advice API in Spring.NET"
description: "The types of advice: around, before, throws, after returning and introductions."
---

<div id="aop-advice-types"></div>

Let's now look at how Spring.NET AOP handles advice.

## Advice Lifecycle {#aop-introduction-advice-lifecycle}

Spring.NET advices can be shared across all advised objects, or unique to each advised object. This corresponds to *per-class* or *per-instance* advice.

Per-class advice is used most often. It is appropriate for generic advice such as transaction advisors. These do not depend on the state of the proxied object or add new state; they merely act on the method and arguments.

Per-instance advice is appropriate for introductions, to support mixins. In this case, the advice adds state to the proxied object.

It's possible to use a mix of shared and per-instance advice in the same AOP proxy.

## Advice types {#aop-introduction-advice-types}

Spring.NET provides several advice types out of the box, and is extensible to support arbitrary advice types. Let us look at the basic concepts and standard advice types.

### Interception Around Advice

The most fundamental advice type in Spring.NET is *interception around advice*.

Spring.NET is compliant with the AOP Alliance interface for around advice using method interception. Around advice is implemented using the following interface:

```csharp
public interface IMethodInterceptor : IInterceptor
{
    object Invoke(IMethodInvocation invocation);
}
```

The `IMethodInvocation` argument to the `Invoke()` method exposes the method being invoked; the target joinpoint; the AOP proxy; and the arguments to the method. The `Invoke()` method should return the invocation's result: the return value of the joinpoint.

A simple `IMethodInterceptor` implementation looks as follows:

```csharp
public class DebugInterceptor : IMethodInterceptor {

    public object Invoke(IMethodInvocation invocation) {
        Console.WriteLine("Before: invocation=[{0}]", invocation);
        object rval = invocation.Proceed();
        Console.WriteLine("Invocation returned");
        return rval;
    }
}
```

Note the call to the IMethodInvocation's `Proceed()` method. This proceeds down the interceptor chain towards the joinpoint. Most interceptors will invoke this method, and return its return value. However, an IMethodInterceptor, like any around advice, can return a different value or throw an exception rather than invoke the `Proceed()` method. However, you don't want to do this without good reason!

### Before advice

A simpler advice type is a **before advice**. This does not need an `IMethodInvocation` object, since it will only be called before entering the method.

The main advantage of a before advice is that there is no need to invoke the `Proceed()` method, and therefore no possibility of inadvertently failing to proceed down the interceptor chain.

The `IMethodBeforeAdvice` interface is shown below.

```csharp
public interface IMethodBeforeAdvice : IBeforeAdvice
{
    void Before(MethodInfo method, object[] args, object target);
}
```

Note the return type is `void`. Before advice can insert custom behaviour before the joinpoint executes, but cannot change the return value. If a before advice throws an exception, this will abort further execution of the interceptor chain. The exception will propagate back up the interceptor chain. If it is unchecked, or on the signature of the invoked method, it will be passed directly to the client; otherwise it will be wrapped in an unchecked exception by the AOP proxy.

An example of a before advice in Spring.NET, which counts all methods that return normally:

```csharp
public class CountingBeforeAdvice : IMethodBeforeAdvice {

    private int count;

    public void Before(MethodInfo method, object[] args, object target) {
        ++count;
    }

    public int Count  {
        get { return count; }
    }
}
```

*Before advice can be used with any pointcut.*

### Throws advice {#aop-introduction-advice-types-throws}

Throws advice is invoked after the return of the joinpoint if the joinpoint threw an exception. The `Spring.Aop.IThrowsAdvice` interface does not contain any methods: it is a tag interface identifying that the implementing advice object implements one or more typed throws advice methods. These throws advice methods must be of the form:

```csharp
AfterThrowing([MethodInfo method, Object[] args, Object target], Exception subclass)
```

Throws-advice methods must be named `'AfterThrowing'`. The return value will be ignored by the Spring.NET AOP framework, so it is typically `void`. With regard to the method arguments, only the last argument is required. Thus there are *exactly* one *or* four arguments, depending on whether the advice method is interested in the method, method arguments and the target object.

The following method snippets show examples of throws advice.

This advice will be invoked if a `RemotingException` is thrown (including subclasses):

```csharp
public class RemoteThrowsAdvice : IThrowsAdvice {

    public void AfterThrowing(RemotingException ex) {
        // Do something with remoting exception
    }
}
```

The following advice is invoked if a `SqlException` is thrown. Unlike the above advice, it declares 4 arguments, so that it has access to the invoked method, method arguments and target object:

```csharp
public class SqlExceptionThrowsAdviceWithArguments : IThrowsAdvice {

    public void AfterThrowing(MethodInfo method, object[] args, object target, SqlException ex) {
        // Do something will all arguments
    }
}
```

The final example illustrates how these two methods could be used in a single class, which handles both `RemotingException` and `SqlException`. Any number of throws advice methods can be combined in a single class, as can be seen in the following example.

```csharp
public class CombinedThrowsAdvice : IThrowsAdvice {

    public void AfterThrowing(RemotingException ex)  {
        // Do something with remoting exception
    }

    public void AfterThrowing(MethodInfo method, object[] args, object target, SqlException ex) {
        // Do something will all arguments
    }
}
```

Finally, it is worth stating that throws advice is only applied to the actual exception being thrown. What does this mean? Well, it means that if you have defined some throws advice that handles `RemotingException`s, the applicable `AfterThrowing` method will **only** be invoked if the type of the thrown exception is `RemotingException`... if a `RemotingException` has been thrown and subsequently wrapped inside another exception before the exception bubbles up to the throws advice interceptor, then the throws advice that handles `RemotingException`s will **never** be called. Consider a business method that is advised by throws advice that handles `RemotingException`s; if during the course of a method invocation said business method throws a RemoteException... and subsequently wraps said `RemotingException` inside a business-specific `BadConnectionException` (see the code snippet below) before throwing the exception, then the throws advice will never be able to respond to the `RemotingException`... because all the throws advice sees is a `BadConnectionException`. The fact that the `RemotingException` is wrapped up inside the `BadConnectionException` is immaterial.

```csharp
public void BusinessMethod()
{
    try
    {
        // do some business operation...
    }
    catch (RemotingException ex)
    {
        throw new BadConnectionException("Couldn't connect.", ex);
    }
}
```

:::note

Please note that throws advice can be used with any pointcut.

:::

### After Returning advice

An after returning advice in Spring.NET must implement the `Spring.Aop.IAfterReturningAdvice` interface, shown below:

```csharp
public interface IAfterReturningAdvice : IAdvice
{
  void AfterReturning(object returnValue, MethodBase method, object[] args, object target);
}
```

An after returning advice has access to the return value (which it cannot modify), invoked method, methods arguments and target.

The following after returning advice counts all successful method invocations that have not thrown exceptions:

```csharp
public class CountingAfterReturningAdvice : IAfterReturningAdvice {
    private int count;

    public void AfterReturning(object returnValue, MethodBase m, object[] args, object target) {
        ++count;
    }

    public int Count  {
        get { return count; }
    }
}
```

This advice doesn't change the execution path. If it throws an exception, this will be thrown up the interceptor chain instead of the return value.

:::note

Please note that after-returning advice can be used with any pointcut.

:::

### Advice Ordering {#aop-advice-ordering}

When multiple pieces of advice want to run on the same joinpoint the precedence is determined by having the advice implement the IOrdered interface or by specifying order information on an advisor.

### Introduction advice

Spring.NET allows you to add new methods and properties to an advised class. This would typically be done when the functionality you wish to add is a crosscutting concern and want to introduce this functionality as a change to the static structure of the class hierarchy. For example, you may want to cast objects to the introduction interface in your code. Introductions are also a means to emulate multiple inheritance.

Introduction advice is defined by using a normal interface declaration that implements the tag interface `IAdvice`.

:::note

The need for implementing this marker interface will likely be removed in future versions.

:::

As an example, consider the interface `IAuditable` that describes the last modified time of an object.

```csharp
public interface IAuditable : IAdvice
{
    DateTime LastModifiedDate
    {
        get;
        set;
    }
}
```

where

```csharp
public interface IAdvice
{
}
```

Access to the advised object can be obtained by implementing the interface `ITargetAware`

```csharp
public interface ITargetAware
{
  IAopProxy TargetProxy
  {
    set;
  }
}
```

with the `IAopProxy` reference providing a layer of indirection through which the advised object can be accessed.

```csharp
public interface IAopProxy
{
  object GetProxy();
}
```

A simple class that demonstrates this functionality is shown below.

```csharp
public interface IAuditable : IAdvice, ITargetAware
{
    DateTime LastModifiedDate
    {
        get;
        set;
    }
}
```

A class that implements this interface is shown below.

```csharp
public class AuditableMixin : IAuditable
{
    private DateTime date;
    private IAopProxy targetProxy;

    public AuditableMixin()
    {
      date = new DateTime();
    }

    public DateTime LastModifiedDate
    {
       get { return date; }
       set { date = value; }
    }

    public IAopProxy TargetProxy
    {
       set { targetProxy = value; }
    }
}
```

Introduction advice is not associated with a pointcut, since it applies at the class and not the method level. As such, introductions use their own subclass of the interface `IAdvisor`, namely `IIntroductionAdvisor`, to specify the types that the introduction can be applied to.

```csharp
public interface IIntroductionAdvisor : IAdvisor
{
    ITypeFilter TypeFilter { get; }

    Type[] Interfaces { get; }

    void ValidateInterfaces();
}
```

The `TypeFilter` property returns the filter that determines which target classes this introduction should apply to.

The `Interfaces` property returns the interfaces introduced by this advisor.

The `ValidateInterfaces()` method is used internally to see if the introduced interfaces can be implemented by the introduction advice.

Spring.NET provides a default implementation of this interface (the `DefaultIntroductionAdvisor` class) that should be sufficient for the majority of situations when you need to use introductions. The most simple implementation of an introduction advisor is a subclass that simply passes a new instance the base constructor. Passing a new instance is important since we want a new instance of the mixin classed used for each advised object.

```csharp
public class AuditableAdvisor : DefaultIntroductionAdvisor
{
  public AuditableAdvisor() : base(new AuditableMixin())
  {
  }
}
```

Other constructors let you explicitly specify the interfaces of the class that will be introduced. See the SDK documentation for more details.

We can apply this advisor Programatically, using the `IAdvised.AddIntroduction()`, method, or (the recommended way) in XML configuration using the `IntroductionNames` property on `ProxyFactoryObject`, which will be discussed later.

*Unlike the AOP implementation in the Spring Framework for Java, introduction advice in Spring.NET is not implemented as a specialized type of interception advice. The advantage of this approach is that introductions are not kept in the interceptor chain, which allows some significant performance optimizations. When a method is called that has no interceptors, a direct call is used instead of reflection regardless of whether the target method is on the target object itself or one of the introductions. This means that introduced methods perform the same as target object methods, which could be useful for adding introductions to fine grained objects. The disadvantage is that if the mixin functionality would benefit from having access to the calling stack, it is not available. Introductions with this functionality will be addressed in a future version of Spring.NET AOP.*
