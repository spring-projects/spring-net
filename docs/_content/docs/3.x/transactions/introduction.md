---
title: "Introduction"
description: "What the transaction support of Spring.NET offers."
---

<div id="tx-introduction"></div>

Spring.NET provides a consistent abstraction for transaction management that provides the following benefits

- Provides a consistent programming model across different transaction APIs such as ADO.NET, Enterprise Services, System.Transactions, and NHibernate.
- Support for [declarative transaction management](declarative-transactions.md) with any of the above data access technologies
- Provides a simple API for [programmatic](programmatic-transactions.md) transaction management
- Integrates with Spring's high level persistence integration APIs such as AdoTemplate.

This chapter is divided up into a number of sections, each detailing one of the value-adds or technologies of the Spring Framework's transaction support. The chapter closes with some discussion of best practices surrounding transaction management.

- The first section, entitled [Motivations](motivations.md) describes why one would want to use the Spring Framework's transaction abstraction as opposed to using System.Transactions or a specific data access technology transaction API.
- The second section, entitled [Key Abstractions](key-abstractions.md) outline the core classes as well as how to configure them.
- Th third section, entitled [Declarative transaction management](declarative-transactions.md), covers support for declarative transaction management.
- The fourth section, entitled [Programmatic transaction management](programmatic-transactions.md), covers support for programmatic transaction management.
