---
title: "Advisor API in Spring.NET"
description: "Combine an advice and a pointcut."
---

<div id="aop-advisors"></div>

In Spring.NET, an advisor is a modularization of an aspect. Advisors typically incorporate both an advice and a pointcut.

Apart from the special case of introductions, any advisor can be used with any advice. The `Spring.Aop.Support.DefaultPointcutAdvisor` class is the most commonly used advisor implementation. For example, it can be used with a `IMethodInterceptor`, `IBeforeAdvice` or `IThrowsAdvice` and any pointcut definition.

Other convenience implementations provided are: `AttributeMatchMethodPointcutAdvisor` shown in usage previously in [Attribute pointcuts](pointcuts.md#aop-attribute-pointcut) for use with attribute based pointcuts. `RegularExpressionMethodPointcutAdvisor` that will apply pointcuts based on the matching a regular expression to method names.

It is possible to mix advisor and advice types in Spring.NET in the same AOP proxy. For example, you could use a interception around advice, throws advice and before advice in one proxy configuration: Spring.NET will automatically create the necessary interceptor chain.
