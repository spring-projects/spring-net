---
title: "Migrating from 1.1 M2"
description: "The changes to make in an application that used Spring.NET 1.1 M2."
---

<div id="migration"></div>

## Introduction {#M2RC1-introduction}

Several API changes were made after 1.1 M2 (before 1.1 RC1)due primarily by the need to refactor the code base to remove circular dependency cycles, which are now all removed. Class and schema name changes were also made to provide a more consistent naming convention across the codebase. As a result of these changes, you can not simply drop in the new .dlls as you may have done in previous release. This document serves as a high level guide to the most likely areas where you will need to make changes to either your configuration or your code.

The file, [BreakingChanges-1.1.txt](https://github.com/spring-projects/spring-net/blob/v3.1.0/doc/BreakingChanges-1.1.txt), in the root directory of the distribution contains the full listing of breaking changes made for RC1 and higher

## Important Changes {#migration-changes}

This section covers the common areas were you will need to make changes in code/configuration when migration from M2 to RC1or higher.

### Namespaces

Note: If you previously installed Spring .xsd files to your VS.NET installation directory, remove them manually, and copy over the new ones, which have the -1.1.xsd suffix.

The names of the section handlers to register custom schemas has changed, from ConfigParsersSectionHandler to `NamespaceParsersSectionHandler`.

The target namespaces have changed, the 'directory' named /schema/ has been removed. For example, the target schema changed from `http://www.springframework.net/schema/tx` to `http://www.springframework.net/tx`.

A typical declaration to use custom schemas within your configuration file looks like this

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database"
         xmlns:tx="http://www.springframework.net/tx"
         xmlns:aop="http://www.springframework.net/aop">
```

The class `XmlParserRegistry` was renamed to `NamespaceParserRegistry`.

Renamed `Spring.Validation.ValidationConfigParser` to `Spring.Validation.Config.ValidationNamespaceParser`

Renamed from `DatabaseConfigParser` to `DatabaseNamespaceParser`

Renamed/Moved `Remoting.RemotingConfigParser` to `Remoting.Config.RemotingNamespaceParser`

A typical registration of custom parsers within your configuration file looks like this

```xml
<configuration>
<configSections>
  <sectionGroup name="spring">
    <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core"/>
   </sectionGroup>
</configSections>

<spring>
  <parsers>
    <parser type="Spring.Aop.Config.AopNamespaceParser, Spring.Aop" />
    <parser type="Spring.Data.Config.DatabaseNamespaceParser, Spring.Data" />
    <parser type="Spring.Transaction.Config.TxNamespaceParser, Spring.Data" />
  </parsers>
</spring>
```

A manual registration would look like this

```csharp
NamespaceParserRegistry.RegisterParser(typeof(AopNamespaceParser));
NamespaceParserRegistry.RegisterParser(typeof(DatabaseNamespaceParser));
NamespaceParserRegistry.RegisterParser(typeof(TxNamespaceParser));
```

### Core

Moved Spring.Util.DynamicReflection to Spring.Reflection.Dynamic

Moved TypeRegistry and related classes from Spring.Context.Support to Spring.Core.TypeResolution

Moved Spring.Objects.TypeConverters to Spring.Core.TypeConvesion

### Web

Moved Spring.Web.Validation to Spring.Web.UI.Validation

### Data

Changed schema to use 'provider' instead of 'dbProvider' element, usage is now \<db:provider ... /> and not \<db:dbProvider .../>

Moved TransactionTemplate, TransactionDelegate and ITransactionCallback from Spring.Data to Spring.Data.Support

Moved AdoTemplate, AdoAccessor, AdoDaoSupport, RowMapperResultSetExtractor from Spring.Data to Spring.Data.Core

Moved AdoPlatformTransactionManager, ServiceDomainPlatformTransactionManager, and TxScopeTransactionManager from Spring.Data to Spring.Data.Core

## Support for .NET 4

Beginning with the 1.3.2 release of Spring.NET, full compatibility with the .NET 4 Common Language Runtime (CLR) is provided via a comprehensive collection of Spring.NET compiled assemblies specifically targeting the .NET 4 framework. Spring.NET 1.3.1 provided interim support for .NET 4 via the approach typically refered to as *In-Process Side-by-Side* or just *In-Proc SxS*.

:::note

For more information on the In-Process Side-by-Side support introduced into the .NET 4 Framework, see the MSDN Magazine article located here: [`http://msdn.microsoft.com/en-us/magazine/ee819091.aspx`](http://msdn.microsoft.com/en-us/magazine/ee819091.aspx)

:::

Beginning with Spring.NET 1.3.2, this approach is no longer necessary and fuill native support of .NET is now provided.
