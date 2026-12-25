---
title: "Introduction"
description: "What Inversion of Control is, and the interfaces of the container."
---

<div id="objects-introduction"></div>

This chapter covers the Spring Framework implementation of the Inversion of Control (IoC) [^1] principle

The `Spring.Core` assembly is the basis for Spring.NET's IoC container. The [`IObjectFactory`](http://www.springframework.net/doc-latest/api/net-2.0/html/Spring.Core~Spring.Objects.Factory.IObjectFactory.html) interface provides an advanced configuration mechanism capable of managing any type of object. [`IApplicationContext`](http://www.springframework.net/doc-latest/api/net-2.0/html/Spring.Core~Spring.Context.IApplicationContext.html) is a sub-interface of `IObjectFactory`. It adds easier integration with Spring.NET's Aspect Oriented Programming (AOP) features, message resource handling (for use in internationalization), event propagation and application layer-specific context such as `WebApplicationContext` for use in web applications.

In short, the `IObjectFactory` provides the configuration framework and basic functionality, and the `IApplicationContext` adds more enterprise-specific functionality. The `IApplicationContext` is a complete superset of the `IObjectFactory` and is used exclusively in this chapter in descriptions of Spring's IoC container.

If you are new to Spring.NET or IoC containers in general, you may want to consider starting with [IoC Quickstarts](../ioc-quickstarts.md), which contains a number of introductory level examples that actually demonstrate a lot of what is described in detail below. Don't worry if you don't absorb everything at once... those examples serve only to paint a picture of how Spring.NET hangs together in really broad brushstrokes. Once you have finished with those examples, you can come back to this section which will fill in all the fine detail.

[^1]: See the section entitled [Inversion of Control](../background.md#background-ioc)
