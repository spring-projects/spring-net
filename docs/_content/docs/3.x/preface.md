---
title: "Preface"
description: "Why the Spring Framework exists, what this manual covers, and where to ask for help."
---

<div id="preface"></div>

Developing software applications is hard enough even with good tools and technologies. Spring provides a light-weight solution for building enterprise-ready applications. Spring provides a consistent and transparent means to configure your application and integrate [AOP](aop/introduction.md) into your software. Highlights of Spring's functionality are providing declarative transaction management for your middle tier as well as a full-featured ASP.NET framework.

Spring could potentially be a one-stop-shop for many areas of enterprise application development; however, Spring is modular, allowing you to use just those parts of it that you need, without having to bring in the rest. You can use just the IoC container to configure your application and use traditional ADO.NET based data access code, but you could also choose to use just the [Hibernate integration code](orm.md) or the [ADO.NET abstraction layer](ado-net/introduction.md). Spring has been (and continues to be) designed to be non-intrusive, meaning dependencies on the framework itself are generally none (or absolutely minimal, depending on the area of use).

This document provides a reference guide to Spring's features. Since this document is still to be considered very much work-in-progress, if you have any requests or comments, please post them on the user mailing list or on the support forums at [forum.springframework.net](https://web.archive.org/web/20100626045651/http://forum.springframework.net/).

Before we go on, a few words of gratitude are due to Christian Bauer (of the [Hibernate](http://www.hibernate.org/) team), who prepared and adapted the DocBook-XSL software in order to be able to create Hibernate's reference guide, thus also allowing us to create this one. Also thanks to Russell Healy for doing an extensive and valuable review of some of the material.
