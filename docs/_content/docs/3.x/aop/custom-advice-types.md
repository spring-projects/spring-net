---
title: "Defining new Advice types"
description: "Support advice types of your own."
---

<div id="aop-extensibility"></div>

Spring.NET AOP is designed to be extensible. While the interception implementation strategy is presently used internally, it is possible to support arbitrary advice types in addition to interception around, before, throws, and after returning advice, which are supported out of the box.

The `Spring.Aop.Framework.Adapter` package is an SPI (Service Provider Interface) package allowing support for new custom advice types to be added without changing the core framework. The only constraint on a custom Advice type is that it must implement the `AopAlliance.Aop.IAdvice` tag interface.

Please refer to the `Spring.Aop.Framework.Adapter` namespace documentation for further information.
