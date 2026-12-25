---
title: "Introduction"
description: "What the ADO.NET support of Spring.NET offers."
---

<div id="ado-introduction"></div>

Spring provides an abstraction for data access via ADO.NET that provides the following benefits and features

- Consistent and comprehensive database provider interfaces for both .NET 1.1 and 2.0
- Integration with Spring's transaction management features.
- Template style use of DbCommand that removes the need to write typical ADO.NET boiler-plate code.
- 'One-liner' implementations for the most common database usage patterns lets you focus on the 'meat' of your ADO.NET code.
- Easy database parameter creation/management
- Provider independent exceptions with database error codes and higher level DAO exception hierarchy.
- Centralized resource management for connections, commands, data readers, etc.
- Simple DataReader to Object mapping framework.

This chapter is divided up into a number of sections that describe the major areas of functionality within Spring's ADO.NET support.

- Motivations - describes why one should consider using Spring's ADO.NET features as compared to using 'raw' ADO.NET API.
- Provider Abstraction - a quick overview of Spring's provider abstraction.
- Approaches to ADO.NET Data Access - Discusses the two styles of Spring's ADO.NET data access classes - template and object based.
- Introduction to AdoTemplate - Introduction to the design and core methods of the central class in Spring's ADO.NET support.
- Exception Translation - Describes the features of Spring's data access exceptions
- Parameter Management - Convenience classes and methods for easy parameter management.
- Custom IDataReader implementations - Strategy for providing custom implementations of IDataReader. This can be used to centralized and transparently map DBNull values to CLR types when accessing an IDataReader or to provide extended mapping functionality in sub-interfaces.
- Basic data access operations - Usage of AdoTemplate for IDbCommand 'ExecuteScalar' and 'ExecuteNonScalar' functionality
- Queries and Lightweight Object Mapping - Using AdoTemplate to map result sets into objects
- DataSet and DataTable operations - Using AdoTemplate with DataSets and DataTables
- Modeling ADO.NET operations as .NET objects - An object-oriented approach to data access operations.
