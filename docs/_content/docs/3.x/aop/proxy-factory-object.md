---
title: "Using the ProxyFactoryObject to create AOP proxies"
description: "Create AOP proxies in the configuration of the container."
---

<div id="aop-proxyfactoryobject"></div>

If you're using the Spring.NET IoC container for your business objects - generally a good idea - you will want to use one of Spring.NET's AOP-specific `IFactoryObject` implementations (remember that a factory object introduces a layer of indirection, enabling it to create objects of a different type - [Setting a reference using the members of other objects and classes.](../ioc-container/dependencies.md#objects-advancedproperty-setting)).

The basic way to create an AOP proxy in Spring.NET is to use the `Spring.Aop.Framework.ProxyFactoryObject` class. This gives complete control over ordering and application of the pointcuts and advice that will apply to your business objects. However, there are simpler options that are preferable if you don't need such control.

## Basics {#aop-pfb-1}

The `ProxyFactoryObject`, like other Spring.NET `IFactoryObject` implementations, introduces a level of indirection. If you define a `ProxyFactoryObject` with name `foo`, what objects referencing `foo` see is not the `ProxyFactoryObject` instance itself, but an object created by the `ProxyFactoryObject's` implementation of the `GetObject()` method. This method will create an AOP proxy wrapping a target object.

One of the most important benefits of using a `ProxyFactoryObject` or other IoC-aware classes that create AOP proxies, is that it means that advice and pointcuts can also be managed by IoC. This is a powerful feature, enabling certain approaches that are hard to achieve with other AOP frameworks. For example, an advice may itself reference application objects (besides the target, which should be available in any AOP framework), benefiting from all the pluggability provided by Dependency Injection.

## ProxyFactoryObject Properties {#aop-pfb-2}

Like most `IFactoryObject` implementations provided with Spring.NET, the `ProxyFactoryObject` is itself a Spring.NET configurable object. Its properties are used to:

- Specify the target object that is to be proxied.
- Specify the advice that is to be applied to the proxy.

Some key properties are inherited from the `Spring.Aop.Framework.ProxyConfig` class: this class is the superclass for all AOP proxy factories in Spring.NET. Some of the key properties include:

- `ProxyTargetType`: a boolean value that should be set to true if the target class is to be proxied directly, as opposed to just proxying the interfaces exposed on the target class.
- `Optimize`: whether to apply aggressive optimization to created proxies. Don't use this setting unless you understand how the relevant AOP proxy handles optimization. The exact meaning of this flag will differ between proxy implementations and will generally result in a trade off between proxy creation time and runtime performance. Optimizations may be ignored by certain proxy implementations and may be disabled silently based on the value of other properties such as `ExposeProxy`.
- `IsFrozen`: whether advice changes should be disallowed once the proxy factory has been configured. The default is false.
- `ExposeProxy`: whether the current proxy should be exposed via the `AopContext` so that it can be accessed by the target. (It's available via the `IMethodInvocation` without the need for the `AopContext`.) If a target needs to obtain the proxy and `ExposeProxy` is `true`, the target can use the `AopContext.CurrentProxy` property.
- `AopProxyFactory`: the implementation of `IAopProxyFactory` to use when generating a proxy. Offers a way of customizing whether to use remoting proxies, IL generation or any other proxy strategy. The default implementation will use IL generation to create composition-based proxies.

Other properties specific to the `ProxyFactoryObject` class include:

- `ProxyInterfaces`: the array of `string` interface names we're proxying.

- `InterceptorNames`: `string` array of `IAdvisor`, interceptor or other advice names to apply. Ordering is significant... first come, first served that is. The first interceptor in the list will be the first to be able to interceptor the invocation (assuming it concerns a regular MethodInterceptor or BeforeAdvice).

  The names are object names in the current container, including objectnames from container hierarchies. You can't mention object references here since doing so would result in the `ProxyFactoryObject` ignoring the singleton setting of the advise.

- `IntroductionNames`: The names of objects in the container that will be used as introductions to the target object. If the object referred to by name does not implement the `IIntroductionAdvisor` it will be passed to the default constructor of `DefaultIntroductionAdvisor` and all of the objects interfaces will be added to the target object. Objects that implement the `IIntroductionAdvisor` interface will be used as is, giving you a finer level of control over what interfaces you may want to expose and the types for which they will be matched against.

- `IsSingleton`: whether or not the factory should return a single proxy object, no matter how often the `GetObject()` method is called. Several `IFactoryObject` implementations offer such a method. The default value is `true`. If you would like to be able to apply advice on a per-proxy object basis, use a `IsSingleton` value of `false` and a `IsFrozen` value of `false`. If you want to use stateful advice--for example, for stateful mixins--use prototype advices along with a `IsSingleton` value of `false`.

## Proxying Interfaces {#aop-proxying-interfaces}

Let's look at a simple example of `ProxyFactoryObject` in action. This example involves:

- A target object that will be proxied. This is the "personTarget" object definition in the example below.
- An `IAdvisor` and an `IInterceptor` used to provide advice.
- An AOP proxy object definition specifying the target object (the personTarget object) and the interfaces to proxy, along with the advices to apply.

```xml
<object id="personTarget" type="MyCompany.MyApp.Person, MyCompany">
    <property name="name" value="Tony"/>
    <property name="age" value="51"/>
</object>

<object id="myCustomInterceptor" type="MyCompany.MyApp.MyCustomInterceptor, MyCompany">
    <property name="customProperty" value="configuration string"/>
</object>

<object id="debugInterceptor" type="Spring.Aop.Advice.DebugAdvice, Spring.Aop">
</object>

<object id="person" type="Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop">

    <property name="proxyInterfaces" value="MyCompany.MyApp.IPerson"/>

    <property name="target" ref="personTarget"/>

    <property name="interceptorNames">
        <list>
            <value>debugInterceptor</value>
            <value>myCustomInterceptor</value>
        </list>
    </property>

</object>
```

Note that the `InterceptorNames` property takes a list of `strings`: the object names of the interceptor or advisors in the current context. Advisors, interceptors, before, after returning and throws advice objects can be used. The ordering of advisors is significant.

*You might be wondering why the list doesn't hold object references. The reason for this is that if the `ProxyFactoryObject's` singleton property is set to false, it must be able to return independent proxy instances. If any of the advisors is itself a prototype, an independent instance would need to be returned, so it's necessary to be able to obtain an instance of the prototype from the context; holding a reference isn't sufficient.*

The "person" object definition above can be used in place of an `IPerson` implementation, as follows:

```csharp
IPerson person = (IPerson) factory.GetObject("person");
```

Other objects in the same IoC context can express a strongly typed dependency on it, as with an ordinary .NET object:

```xml
<object id="personUser" type="MyCompany.MyApp.PersonUser, MyCompany">
    <property name="person" ref="person"/>
</object>
```

The `PersonUser` class in this example would expose a property of type `IPerson`. As far as it's concerned, the AOP proxy can be used transparently in place of a "real" person implementation. However, its type would be a proxy type. It would be possible to cast it to the `IAdvised` interface (discussed below).

It's possible to conceal the distinction between target and proxy using an anonymous *inline object*, as follows. (for more information on inline objects see [Inner objects](../ioc-container/dependencies.md#objects-inline-object).) Only the `ProxyFactoryObject` definition is different; the advice is included only for completeness:

```xml
<object id="myCustomInterceptor" type="MyCompany.MyApp.MyCustomInterceptor, MyCompany">
    <property name="customProperty" value="configuration string"/>
</object>

<object id="debugInterceptor" type="Spring.Aop.Advice.DebugAdvice, Spring.Aop">
</object>

<object id="person" type="Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop">

    <property name="proxyInterfaces" value="MyCompany.MyApp.IPerson"/>

    <property name="target">
      <!-- Instead of using a reference to target, just use an inline object -->
      <object type="MyCompany.MyApp.Person, MyCompany">
        <property name="name" value="Tony"/>
        <property name="age" value="51"/>
      </object>
    </property>

    <property name="interceptorNames">
        <list>
            <value>debugInterceptor</value>
            <value>myCustomInterceptor</value>
        </list>
    </property>

</object>
```

This has the advantage that there's only one object of type `Person`: useful if we want to prevent users of the application context obtaining a reference to the un-advised object, or need to avoid any ambiguity with Spring IoC *autowiring*. There's also arguably an advantage in that the ProxyFactoryObject definition is self-contained. However, there are times when being able to obtain the un-advised target from the factory might actually be an *advantage*: for example, in certain test scenarios.

## Applying advice on a per-proxy basis.

Let's look at an example of configuring the proxy objects retrieved from `ProxyFactoryObject`.

```xml
<!-- create the object to reference -->
<object id="RealObjectTarget" type="MyRealObject" singleton="false"/>
<!-- create the proxied object for everyone to use-->
<object id="MyObject" type="Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop">
<property name="proxyInterfaces" value="MyInterface" />
<property name="isSingleton" value="false"/>
<property name="targetName" value="RealObjectTarget" />
</object>
```

If you are using a prototype as the target you must set the `TargetName` property with the name/object id of your object and not use the property `Target` with a reference to that object. This will then allow a new proxy to be created around a new prototype target instance.

Consider the above Spring.Net object configuration. Notice that the `IsSingleton` property of the `ProxyFactoryObject` instance is set to false. This means that each proxy object will be unique. Thus, you can configure each proxy object with its' own individual advice(s) using the following syntax

```csharp
// Will return un-advised instance of proxy object
MyInterface myProxyObject1 = (MyInterface)ctx.GetObject("MyObject");

// myProxyObject1 instance now has an advice attached to it.
IAdvised advised = (IAdvised)myProxyObject1;
advised.AddAdvice( new DebugAdvice() );

// Will return a new, un-advised instance of proxy object
MyInterface myProxyObject2 = (MyInterface)ctx.GetObject("MyObject");
```

## Proxying Classes

What if you need to proxy a class, rather than one or more interfaces?

Imagine that in our example above, there was no `IPerson` interface, rather we needed to advise a class called `Person` that didn't implement any business interface. In this case the `ProxyFactoryObject` will proxy all public virtual methods and properties if no interfaces are explicitly specified or if no interfaces are found to be present on the target object. One can configure Spring.NET to force the use of class proxies, rather than interface proxies, by setting the `ProxyTargetType` property on the `ProxyFactoryObject` above to true.

Class proxying works by generating a subclass of the target class at runtime. Spring.NET configures this generated subclass to delegate method calls to the original target: the subclass is used to implement the *Decorator* pattern, weaving in the advice.

Class proxying should generally be transparent to users. However, there is an important issue to consider: *Non-`virtual` methods can't be advised, as they can't be overridden.* This may be a limiting factor when using existing code as it has been common practice not to declare methods as virtual by default.

## Concise proxy definitions

Especially when defining transactional proxies, if you do not make use of the transaction namespace, you may end up with many similar proxy definitions. The use of parent and child object definitions, along with inner object definitions, can result in much cleaner and more concise proxy definitions.

First a parent, template, object definition is created for the proxy:

```xml
<object id="txProxyTemplate"  abstract="true"
        type="Spring.Transaction.Interceptor.TransactionProxyFactoryObject, Spring.Data">

    <property name="PlatformTransactionManager" ref="adoTransactionManager"/>
    <property name="TransactionAttributes">
        <name-values>
            <add key="*" value="PROPAGATION_REQUIRED"/>
        </name-values>
    </property>
</object>
```

This will never be instantiated itself, so may actually be incomplete. Then each proxy which needs to be created is just a child object definition, which wraps the target of the proxy as an inner object definition, since the target will never be used on its own anyway.

```xml
<object name="testObjectManager" parent="txProxyTemplate">
        <property name="Target">
            <object type="Spring.Data.TestObjectManager, Spring.Data.Integration.Tests">
                <property name="TestObjectDao" ref="testObjectDao"/>
            </object>
        </property>
</object>
```

It is of course possible to override properties from the parent template, such as in this case, the transaction propagation settings:

```xml
<object name="testObjectManager" parent="txProxyTemplate">
        <property name="Target">
            <object type="Spring.Data.TestObjectManager, Spring.Data.Integration.Tests">
                <property name="TestObjectDao" ref="testObjectDao"/>
            </object>
        </property>
        <property name="TransactionAttributes">
            <name-values>
                <add key="Save*" value="PROPAGATION_REQUIRED"/>
                <add key="Delete*" value="PROPAGATION_REQUIRED"/>
                <add key="Find*" value="PROPAGATION_REQUIRED,readonly"/>
            </name-values>
        </property>
</object>
```

Note that in the example above, we have explicitly marked the parent object definition as abstract by using the abstract attribute, as described previously, so that it may not actually ever be instantiated. Application contexts (but not simple object factories) will by default pre-instantiate all singletons. It is therefore important (at least for singleton object) that if you have a (parent) object definition which you intend to use only as a template, and this definition specifies a class, you must make sure to set the abstract attribute to true, otherwise the application context will actually try to pre-instantiate it.
