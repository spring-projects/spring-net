---
title: "Manipulating Advised Objects"
description: "Inspect and change the advice of an existing proxy."
---

<div id="aop-advised-objects"></div>

However you create AOP proxies, you can manipulate them using the `Spring.Aop.Framework.IAdvised` interface. Any AOP proxy can be cast to this interface, whatever other interfaces it implements. This interface includes the following methods and properties:

```csharp
public interface IAdvised
{
    IAdvisor[] Advisors {   get; }

    IIntroductionAdvisor[] Introductions { get; }

    void  AddInterceptor(IInterceptor interceptor);

    void  AddInterceptor(int pos, IInterceptor interceptor);

    void  AddAdvisor(IAdvisor advisor);

    void  AddAdvisor(int pos, IAdvisor advisor);

    void  AddIntroduction(IIntroductionAdvisor advisor);

    void  AddIntroduction(int pos, IIntroductionAdvisor advisor);

    int IndexOf(IAdvisor advisor);

    int IndexOf(IIntroductionAdvisor advisor);

    bool RemoveAdvisor(IAdvisor advisor);

    void RemoveAdvisor(int index);

    bool RemoveInterceptor(IInterceptor interceptor);

    bool RemoveIntroduction(IIntroductionAdvisor advisor);

    void RemoveIntroduction(int index);

    void ReplaceIntroduction(int index, IIntroductionAdvisor advisor);

    bool ReplaceAdvisor(IAdvisor a, IAdvisor b);
}
```

The `Advisors` property will return an `IAdvisor` for every advisor, interceptor or other advice type that has been added to the factory. If you added an `IAdvisor`, the returned advisor at this index will be the object that you added. If you added an interceptor or other advice type, Spring.NET will have wrapped this in an advisor with a `IPointcut` that always returns `true`. Thus if you added an `IMethodInterceptor`, the advisor returned for this index will be a `DefaultPointcutAdvisor` returning your `IMethodInterceptor` and an `IPointcut` that matches all types and methods.

The `AddAdvisor()` methods can be used to add any `IAdvisor`. Usually this will be the generic `DefaultPointcutAdvisor`, which can be used with any advice or pointcut (but not for introduction).

By default, it's possible to add or remove advisors or interceptors even once a proxy has been created. The only restriction is that it's impossible to add or remove an introduction advisor, as existing proxies from the factory will not show the interface change. (You can obtain a new proxy from the factory to avoid this problem.)

*It's questionable whether it's advisable (no pun intended) to modify advice on a business object in production, although there are no doubt legitimate usage cases. However, it can be very useful in development: for example, in tests. I have sometimes found it very useful to be able to add test code in the form of an interceptor or other advice, getting inside a method invocation I want to test. (For example, the advice can get inside a transaction created for that method: for example, to run SQL to check that a database was correctly updated, before marking the transaction for roll back.)*

Depending on how you created the proxy, you can usually set a `Frozen` flag, in which case the `IAdvised` `IsFrozen` property will return `true`, and any attempts to modify advice through addition or removal will result in an `AopConfigException`. The ability to freeze the state of an advised object is useful in some cases: For example, to prevent calling code removing a security interceptor.
