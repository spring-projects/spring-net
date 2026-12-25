---
title: "Proxying mechanisms"
description: "Proxies by composition and by inheritance, and when each is used."
---

<div id="aop-proxy-mechanism"></div>

Spring creates AOP proxies built at runtime through the use of the `TypeBuilder` API.

Two types of proxies can be created, composition based or inheritance based. If the target object implements at least one interface then a composition based proxy will be created, otherwise an inheritance based proxy will be created.

The composition based proxy is implemented by creating a type that implements all the interfaces specified on the target object. The actual class name of this dynamic type is 'GUID' like. A private field holds the target object and the dynamic type implementation will first execute any advice before or after making the target object method call on the target object.

The inheritance based mechanism creates a dynamic type that inherits from the target type. This lets you downcast to the target type if needed. Please note that in both cases a target method implementation that calls other methods on the target object will not be advised. To force inheritance based proxies you should either set the `ProxyTargetType` property of a `ProxyFactory` to true or set the XML namespace element `proxy-target-type = true` when using an AOP schema based configuration.

:::note

An important alternative approach to inheritance based proxies is discussed in the next section.

:::

In .NET 2.0 you can define the `InternalsVisibleTo` assembly level attribute to allow access of internal interfaces/classes to specified 'friend' assemblies. If you need to create an AOP proxy on an internal class/interface `[assembly: InternalsVisibleTo("Spring.Proxy")]` and `[assembly: InternalsVisibleTo("Spring.DynamicReflection")]` to your to `AssemblyInfo` file.

## InheritanceBasedAopConfigurer {#aop-inheritancebasedaopconfigurer}

There is an important limitation in the inheritance based proxy as described above, all methods that manipulate the state of the object should be declared as virtual. Otherwise some method invocations get directed to the private 'target' field member and others to the base class. Winform objects are an example of a case where this approach does not apply. To address this limitation, a new post-processing mechanism was introduced in version 1.2 that creates a proxy type without the private 'target' field. Interception advice is added directly in the method body before invoking the base class method.

To use this inheritance based proxy described in the note above, declare an instance of the `InheritanceBasedAopConfigurer`, and `IObjectFactoryPostProcessor`, in your configuration file. Here is an example:

```xml
<object type="Spring.Aop.Framework.AutoProxy.InheritanceBasedAopConfigurer, Spring.Aop">
  <property name="ObjectNames">
      <list>
          <value>Form*</value>
          <value>Control*</value>
      </list>
  </property>
  <property name="InterceptorNames">
      <list>
          <value>debugInterceptor</value>
      </list>
  </property>
</object>

<object id="debugInterceptor" type="AopPlay.DebugInterceptor, AopPlay"/>
```

This configuration style is similar to the autoproxy by name approach described [here](autoproxying.md#aop-nameautoproxy) and is particularly appropriate when you want to apply advice to Winform classes.
