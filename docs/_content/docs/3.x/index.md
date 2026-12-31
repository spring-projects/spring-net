---
title: "The Spring.NET Framework"
description: "The reference documentation of Spring.NET 3.x: the container, AOP, data access, the web, services and integration."
---

This is the manual of Spring.NET 3.x. Its text was last revised for version 2.0, in January 2013. For Spring.NET 4.x, read the [4.x documentation](../4.x/index.md).

## Overview

- [Preface](preface.md)
- [Introduction](introduction.md)
- [Background information](background.md)
- [Migrating from 1.1 M2](migrating-from-1.1-m2.md)

## Core Technologies {#spring-core}

This initial part of the reference documentation covers all of those technologies that are absolutely integral to the Spring Framework.

Foremost amongst these is the Spring Framework's Inversion of Control (IoC) container. A thorough treatment of the Spring Framework's IoC container is closely followed by comprehensive coverage of Spring's Aspect-Oriented Programming (AOP) technologies. The Spring Framework has its own AOP framework, which is conceptually easy to understand, and which successfully addresses the 80% sweet spot of AOP requirements in enterprise programming.

The core functionality also includes an expression language for lightweight scripting and a ui-agnostic validation framework.

Finally, the adoption of the test-driven-development (TDD) approach to software development is certainly advocated by the Spring team, and so coverage of Spring's support for integration testing is covered (alongside best practices for unit testing). The Spring team have found that the correct use of IoC certainly does make both unit and integration testing easier (in that the presence of properties and appropriate constructors on classes makes them easier to wire together on a test without having to set up service locator registries and suchlike)... the chapter dedicated solely to testing will hopefully convince you of this as well.

- [The IoC container](ioc-container/index.md)
- [The IObjectWrapper and Type conversion](object-wrapper-and-type-conversion.md)
- [Resources](resources.md)
- [Threading and Concurrency Support](threading.md)
- [Object Pooling](object-pooling.md)
- [Expression Evaluation](expressions/index.md)
- [Spring.NET miscellanea](path-matching.md)
- [Validation Framework](validation.md)
- [Aspect Oriented Programming with Spring.NET](aop/index.md)
- [Aspect Library](aspect-library.md)
- [Common Logging](logging.md)
- [Testing](testing.md)

## Middle Tier Data Access {#spring-middle-tier}

This part of the reference documentation is concerned with othe middle tier, and specifically the data access responsibilities of said tier.

Spring's comprehensive transaction management support is covered in some detail, followed by thorough coverage of the various middle tier data access frameworks and technologies that the Spring Framework integrates with.

- [Transaction management](transactions/index.md)
- [DAO support](dao-support.md)
- [DbProvider](db-provider.md)
- [Data access using ADO.NET](ado-net/index.md)
- [Object Relational Mapping (ORM) data access](orm.md)

## The Web {#spring-web}

This part of the reference documentation covers the Spring Framework's support for the presentation tier, specifically web-based presentation tiers.

- [Spring.NET Web Framework](web-framework/index.md)
- [ASP.NET AJAX](aspnet-ajax.md)
- [Spring.NET ASP.NET MVC Infrastructure for ASP.NET MVC 2.0](aspnet-mvc-2.md)
- [Spring.NET ASP.NET MVC Infrastructure for ASP.NET MVC 3.0](aspnet-mvc-3.md)

## Services {#spring-services}

This part of the reference documentation covers the Spring Framework's integration with .NET distributed technologies such as .NET Remoting, Enterprise Services, Web Services. Integration with WCF Services is forthcoming. Please refer to the introduction chapter for more details.

- [Introduction to Spring Services](portable-service-abstractions.md)
- [.NET Remoting](remoting.md)
- [.NET Enterprise Services](enterprise-services.md)
- [Web Services](web-services.md)
- [Windows Communication Foundation (WCF)](wcf.md)

## Integration {#spring-integration}

This part of the reference documentation covers the Spring Framework's integration with a number of related enterprise .NET technologies.

- [Message Oriented Middleware - Apache ActiveMQ and TIBCO EMS](messaging-activemq.md)
- [Message Oriented Middleware - TIBCO EMS](messaging-tibco-ems.md)
- [Message Oriented Middleware - MSMQ](messaging-msmq.md)
- [Scheduling and Thread Pooling](scheduling.md)
- [Template Engine Support](templating.md)

## Code-Based Configuration {#spring-codeconfig}

In this reference document, we’ll explore the newest addition to the configuration story for the Spring.NET Dependency Injection container: code-based configuration, or simply CodeConfig, intended to begin to address many of the shortcomings of the XML-based configuration approach.

At the core of Spring.NET is a powerful and flexible dependency injection container, offering object assembly and construction services atop which the remainder of the Spring.NET Framework is based. Historically, the primary manner of configuring this dependency injection container has been XML configuration files. Object definitions, essentially recipes to be used by the container when constructing objects of various types, are expressed in XML and then parsed and interpreted by the container as it is initialized at run-time.

While there are several positive aspects to expressing configuration metadata in XML files, there are also many problems with this approach including the verbosity of XML and its heavy dependence on string-literals which are both prone to typing errors and unusually resistant to most modern refactoring tools in use today. The CodeConfig approach removes these problems by providing a type safe, code-based, approach to dependency injection. It keeps the configuration metadatda external to your class so your class can be a POCO, free of any DI related annotations.

- [Introducing CodeConfig](codeconfig-introduction.md)
- [CodeConfigApplicationContext Reference](codeconfig-application-context.md)
- [Attribute Reference](codeconfig-attributes.md)
- [Sample Applications](codeconfig-samples.md)

## VS.NET Integration {#spring-vsnet}

This part of the reference documentation covers the Spring Framework's integration with VS.NET

- [Visual Studio.NET Integration](visual-studio.md)

## Quickstart applications {#spring-quickstarts}

This part of the reference documentation covers the quickstart applications included with Spring that demonstrate features in a code centric manner.

- [IoC Quickstarts](ioc-quickstarts.md)
- [AOP QuickStart](aop-quickstart.md)
- [Portable Service Abstraction Quick Start](remoting-quickstart.md)
- [Web Quickstarts](web-quickstarts.md)
- [SpringAir - Reference Application](springair.md)
- [ADO.NET Data Access QuickStart](data-access-quickstart.md)
- [Transactions QuickStart](transactions-quickstart.md)
- [NHibernate QuickStart](nhibernate-quickstart.md)
- [Quartz QuickStart](quartz-quickstart.md)
- [NMS QuickStart](activemq-quickstart.md)
- [TIBCO EMS QuickStart](tibco-ems-quickstart.md)
- [MSMQ QuickStart](msmq-quickstart.md)
- [WCF QuickStart](wcf-quickstart.md)

## Spring.NET for Java developers {#spring-javadevelopers}

This part of the reference documentation is for Java developers who would like a quick orientation to what is different between the Java and .NET versions of the framework.

- [Spring.NET for Java Developers](for-java-developers.md)

## Appendices {#spring-appendices}

- [Classic Spring Usage](classic-spring.md)
- [XML Schema-based configuration](xml-schema-configuration.md)
- [Extensible XML authoring](extensible-xml.md)
- [Spring.NET's `spring-objects.xsd`](spring-objects-xsd.md)

## Copyright and authors {#copyright}

By Mark Pollack, Rick Evans, Aleksandar Seovic, Bruno Baia, Erich Eichinger, Federico Spinazzi, Rob Harrop, Griffin Caprio, Ruben Bartelink, Choy Rim, Erez Mazor, Stephen Bohlen and the Spring Java Team.

Copies of this document may be made for your own use and for distribution to others, provided that you do not charge any fee for such copies and further provided that each copy contains this Copyright Notice, whether distributed in print or electronically.

The chapters carry this notice:

> Copyright 2002-2010 the original author or authors.
>
> Licensed under the Apache License, Version 2.0 (the "License"); you may not use this file except in compliance with the License. You may obtain a copy of the License at [http://www.apache.org/licenses/LICENSE-2.0](http://www.apache.org/licenses/LICENSE-2.0)
>
> Unless required by applicable law or agreed to in writing, software distributed under the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied. See the License for the specific language governing permissions and limitations under the License.

The pages were converted from the DocBook sources to Markdown. Links to sites that no longer exist go to copies in the Internet Archive.
