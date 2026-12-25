---
title: Aspects step by step
description: Seven small programs put a logging aspect around a class, from a proxy made by hand to automatic proxies.
---

Seven small programs put a logging aspect around a class, each in another way. The first makes the proxy by hand, and the last lets the container do it. For your own application, combine steps 4 and 7.

```sh
cd examples/Spring/Spring.AopQuickStart/src/Spring.AopQuickStart.Step1
dotnet run
```

The other programs are in `Step2` to `Step7`.

## The class and the aspect

`ServiceCommand` implements the interface `ICommand`, with the methods `Execute` and `UnExecute` and the property `IsUndoCapable`. It writes a line in each method, and knows nothing of logging.

The aspect runs around a call:

<!-- snippet: aspects-step-by-step-advice title="ConsoleLoggingAroundAdvice.cs" {8} -->
```csharp title="ConsoleLoggingAroundAdvice.cs" {8}
public class ConsoleLoggingAroundAdvice : IMethodInterceptor
{
    public object Invoke(IMethodInvocation invocation)
    {
        Console.Out.WriteLine(String.Format(
            "Intercepted call : about to invoke method '{0}'", invocation.Method.Name));

        object returnValue = invocation.Proceed();

        Console.Out.WriteLine(String.Format(
            "Intercepted call : returned '{0}'", returnValue));

        return returnValue;
    }
}
```
<!-- endsnippet -->

`Proceed()` calls the method. [Advice types](../aspects/advice.md) has the other forms.

## 1. A proxy by hand

<!-- snippet: aspects-step-by-step-factory title="Step1/Program.cs" -->
```csharp title="Step1/Program.cs"
ProxyFactory factory = new ProxyFactory(new ServiceCommand());
factory.AddAdvice(new ConsoleLoggingBeforeAdvice());
factory.AddAdvice(new ConsoleLoggingAfterAdvice());
factory.AddAdvice(new ConsoleLoggingThrowsAdvice());
ICommand command = (ICommand)factory.GetProxy();
```
<!-- endsnippet -->

This step uses three separate advice: before the call, after it, and when it throws. The third stays silent until you uncomment the `throw` in `ServiceCommand.UnExecute`. `command` is not the `ServiceCommand` but a proxy with the same interface. [Create a proxy by hand](../aspects/proxy-factory.md) is useful in tests.

## 2. A proxy from the container

<!-- snippet: aspects-step-by-step-container title="Step2/App.config" -->
```xml title="Step2/App.config"
<object id="myServiceCommand" type="Spring.Aop.Framework.ProxyFactoryObject">
  <property name="Target">
    <object type="Spring.AopQuickStart.Commands.ServiceCommand, Spring.AopQuickStart.Common" />
  </property>
  <property name="InterceptorNames">
    <list>
      <value>aroundAdvice</value>
      <value>throwsAdvice</value>
    </list>
  </property>
</object>
```
<!-- endsnippet -->

`myServiceCommand` is now the proxy. Every call passes the aspect, also reading the property:

```text
Intercepted call : about to invoke method 'Execute'
--- ServiceCommand implementation : Execute()... ---
Intercepted call : returned ''
Intercepted call : about to invoke method 'get_IsUndoCapable'
Intercepted call : returned 'True'
```

## 3. Choose methods by name

A pointcut says which methods the aspect is for. Together with the advice, it is an advisor:

<!-- snippet: aspects-step-by-step-name title="Step3/App.config" {7} -->
```xml title="Step3/App.config" {7}
<object id="aroundAdvisor" type="Spring.Aop.Support.NameMatchMethodPointcutAdvisor, Spring.Aop">
  <property name="Advice">
    <object type="Spring.AopQuickStart.Aspects.ConsoleLoggingAroundAdvice, Spring.AopQuickStart.Common" />
  </property>
  <property name="MappedNames">
    <list>
      <value>*Execute</value>
    </list>
  </property>
</object>
```
<!-- endsnippet -->

`get_IsUndoCapable` is gone from the output. `UnExecute` is still there, because `*Execute` matches it, too. Names easily match more than you want.

## 4. Choose methods by attribute

An attribute on the method is exact, and everyone who reads the method sees it:

<!-- snippet: aspects-step-by-step-attribute title="Step4/Commands/AnotherServiceCommand.cs" {1} -->
```csharp title="Step4/Commands/AnotherServiceCommand.cs" {1}
[ConsoleLogging]
public void Execute()
{
    Console.Out.WriteLine("--- AnotherServiceCommand implementation : Execute()... ---");
}
```
<!-- endsnippet -->

<!-- snippet: aspects-step-by-step-attribute-advisor title="Step4/App.config" -->
```xml title="Step4/App.config"
<object id="aroundAdvisor" type="Spring.Aop.Support.AttributeMatchMethodPointcutAdvisor, Spring.Aop">
  <property name="Advice">
    <object type="Spring.AopQuickStart.Aspects.ConsoleLoggingAdvice, Spring.AopQuickStart.Step4" />
  </property>
  <property name="Attribute"
            value="Spring.AopQuickStart.Attributes.ConsoleLoggingAttribute, Spring.AopQuickStart.Step4" />
</object>
```
<!-- endsnippet -->

Now only `Execute` is logged.

## 5. Choose methods by a rule of your own

`ExpressionDynamicPointcutAdvisor` decides at each call, with an expression from the configuration:

```text
MethodInfo.ReturnType == T(System.Void) and Args == null
```

Methods that return nothing and take nothing match: `Execute` and `UnExecute`. The class overrides `Matches` of `DynamicMethodMatcherPointcutAdvisor`. It parses the text at every call, which is slow; parse it once in yours. [Pointcuts](../aspects/pointcuts.md) has shorter ways.

## 6. Add an interface

Here the proxy gives an object a second interface:

<!-- snippet: aspects-step-by-step-introduction title="Step6/Program.cs" {3-4} -->
```csharp title="Step6/Program.cs" {3-4}
ProxyFactory pf = new ProxyFactory(target);
pf.AddAdvisor(new ModificationAdvisor(target.GetType()));
pf.AddIntroduction(new IsModifiedAdvisor());
pf.ProxyTargetType = true;

return (Contact)pf.GetProxy();
```
<!-- endsnippet -->

The proxy of a `Contact` also implements `IIsModified`. An advice looks at each setter, and writes into `IsModified` whether the value was a new one. The next setter overwrites it, so in your own code only ever set it to `true`:

```text
Should flag as modification
```

`ProxyTargetType` is `true` because `Contact` has no interface. The proxy derives from the class then, and its properties have to be `virtual`. [Add an interface to an object](../aspects/introductions.md) explains more.

## 7. Let the container do it

In steps 2 to 5, each object needs a `ProxyFactoryObject`. This creator replaces all objects whose name ends with `Command` by proxies:

<!-- snippet: aspects-step-by-step-auto-proxy title="Step7/App.config" {4,9} -->
```xml title="Step7/App.config" {4,9}
<object type="Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator, Spring.Aop">
  <property name="ObjectNames">
    <list>
      <value>*Command</value>
    </list>
  </property>
  <property name="InterceptorNames">
    <list>
      <value>aroundAdvisor</value>
    </list>
  </property>
</object>
```
<!-- endsnippet -->

The two commands are normal objects in the file, and a third one would need nothing more. The same file has two other creators in comments. The last of them, `DefaultAdvisorAutoProxyCreator`, needs no names: it applies each advisor where its pointcut matches.

## In your application

Mark the methods with an attribute, and use `DefaultAdvisorAutoProxyCreator`. [Add an aspect](../aspects/index.md) shows this in full, in code and in XML. Its limits are in [How proxies work](../aspects/proxies.md).

The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.AopQuickStart).
