---
title: "DbProvider"
description: "Create the ADO.NET objects of a database provider through the IDbProvider abstraction."
---

<div id="dbprovider"></div>

## Introduction {#dbprovider-introduction}

Spring provides a generic factory for creating ADO.NET API artifacts such as `IDbConnection` and `IDbCommand`. The factory API is very similar to the one introduced in .NET 2.0 but adds extra metadata needed by Spring to support features provided by its DAO/ADO.NET framework such as error code translation to a DAO exception hierarchy. The factory itself is configured by using a standard Spring XML based configuration file though it is unlikely you will need to modify those settings yourself, you only need be concerned with using the factory. Out of the box several popular databases are supported and an extension mechanism is available for defining new database providers or modifying existing ones. A custom database namespace for configuration aids in making terse XML based declarations of Spring's database objects you wish to use.

The downside of Spring's factory as compared to the one in .NET 2.0 is that the types returned are lower level interfaces and not the abstract base classes in System.Data.Common. However, there are still 'holes' in the current .NET 2.0 provider classes that are 'plugged' with Spring's provider implementation. One of the most prominent is the that the top level DbException exposes the HRESULT of the remote procedure call, which is not what you are commonly looking for when things go wrong. As such Spring's provider factory exposes the vendor sql error code and also maps that error code onto a consistent data access exception hierarchy. This makes writing portable exception handlers much easier. In addition, the DbParameter class doesn't provide the most common convenient methods you would expect as when using say the SqlServer provider. If you need to access the BCL provider abstraction, you still can through Spring's provider class. Furthermore, a small wrapper around the standard BCL provider abstraction allows for integration with Spring's transaction management facilities, allowing you to create a DbCommand with its connection and transaction properties already set based on the transaction calling context.

## IDbProvider and DbProviderFactory {#dbprovider-dbprovider}

The `IDbProvider` API is shown below and should look familiar to anyone using .NET 2.0 data providers. Note that Spring's DbProvider abstraction can be used on .NET 1.1 in addition to .NET 2.0

```csharp
public interface IDbProvider
{
  IDbCommand CreateCommand();

  object CreateCommandBuilder();

  IDbConnection CreateConnection();

  IDbDataAdapter CreateDataAdapter();

  IDbDataParameter CreateParameter();

  string CreateParameterName(string name);

  string CreateParameterNameForCollection(string name);

  IDbMetadata DbMetadata
  {
      get;
  }

  string ConnectionString
  {
      set;
      get;
  }

  string ExtractError(Exception e);

  bool IsDataAccessException(Exception e);

}
```

ExtractError is used to return an error string for translation into a DAO exception. On .NET 1.1 the method IsDataAccessException is used to determine if the thrown exception is related to data access since in .NET 1.1 there isn't a common base class for database exceptions. CreateParameterName is used to create the string for parameters used in a CommandText object while CreateParameterNameForCollection is used to create the string for a IDataParameter.ParameterName, typically contained inside a IDataParameterCollection.

The class `DbProviderFactory` creates IDbProvider instances given a provider name. The connection string property will be used to set the IDbConnection returned by the factory if present. The provider names, and corresponding database, currently configured are listed below.

- `SqlServer-1.1` - Microsoft SQL Server, provider V1.0.5000.0 in framework .NET V1.1

- `SqlServer-2.0` (aliased to `System.Data.SqlClient`) - Microsoft SQL Server, provider V2.0.0.0 in framework .NET V2.0

- `SqlServerCe-3.1` - Microsoft SQL Server Compact Edition, provider V9.0.242.0

- `SqlServerCe-3.5.1` (aliased to `System.Data.SqlServerCe`) - Microsoft SQL Server Compact Edition, provider V3.5.1.0

- `OleDb-1.1` - OleDb, provider V1.0.5000.0 in framework .NET V1.1

- `OleDb-2.0` (aliased to `System.Data.OleDb`) - OleDb, provider V2.0.0.0 in framework .NET V2.0

- `OracleClient-2.0` (aliased to `System.Data.OracleClient`) - Oracle, Microsoft provider V2.0.0.0

- `OracleODP-2.0` (aliased to `System.DataAccess.Client`) - Oracle, Oracle provider V2.102.2.20 (Oracle 10g)

- `OracleODP-11-2.0` - Oracle, Oracle provider V2.111.7.20 (Oracle 11g)

- `MySql` - MySQL, MySQL provider 1.0.10.1

- `MySql-1.0.9` - MySQL, MySQL provider 1.0.9

- `MySql-5.0` - MySQL, MySQL provider 5.0.7.0

- `MySql-5.0.8.1` - MySQL, MySQL provider 5.0.8.1

- `MySql-5.1` - MySQL, MySQL provider 5.1.2.2

- `MySql-5.1.4` - MySQL, MySQL provider 5.1.2.2

- `MySql-5.2.3` - MySQL, MySQL provider 5.2.3.0

- `MySql-6.1.3` - MySQL, MySQL provider 6.1.3.0

- `MySql-6.2.2` (aliased to `MySql.Data.MySqlClient`) - MySQL, MySQL provider 6.2.2.0

- `Npgsql-1.0` - Postgresql provider 1.0.0.0 (and 1.0.0.1 - were build with same version info)

- `Npgsql-2.0-beta1` - Postgresql provider 1.98.1.0 beta 1

- `Npgsql-2.0` - Postgresql provider 2.0.0.0

- `DB2-9.0.0-1.1` - IBM DB2 Data Provider 9.0.0 for .NET Framework 1.1

- `DB2-9.0.0-2.0` (aliased to `IBM.Data.DB2`) - IBM DB2 Data Provider 9.0.0 for .NET Framework 2.0

- `DB2-9.1.0-1.1` - IBM DB2 Data Provider 9.1.0 for .NET Framework 1.1

- `DB2-9.1.0.2` (aliased to `IBM.Data.DB2.9.1.0`) - IBM DB2 Data Provider 9.1.0 for .NET Framework 2.0

- `iDB2-10.0.0.0` - IBM iSeries DB2 Data Provider 10.0.0.0 for .NET Framework 2.0

- `SQLite-1.0.43` - SQLite provider 1.0.43 for .NET Framework 2.0

- `SQLite-1.0.44` - SQLite provider 1.0.44 for .NET Framework 2.0

- `SQLite-1.0.47` - SQLite provider 1.0.47 for .NET Framework 2.0

- `SQLite-1.0.56` - SQLite provider 1.0.56 for .NET Framework 2.0

- `SQLite-1.0.65` (aliased to System.Data.SQLite) - SQLite provider 1.0.65 for .NET Framework 2.0

- `SQLite-1.0.65` - SQLite provider 1.0.66 for .NET Framework 2.0

- `SQLite-1.0.72` - SQLite provider 1.0.72 for .NET Framework 2.0 from [http://sqlite.phxsoftware.com/](https://web.archive.org/web/20090215010014/http://sqlite.phxsoftware.com/)

- `SQLite-1.0.80` - SQLite provider 1.0.80 for .NET Framework 2.0 SP2 and higher; from [http://system.data.sqlite.org/](http://system.data.sqlite.org/). For the `System.Data.SQLite.Linq` assembly, .NET Framework 3.5 SP1 is required.

  :::note

  The default parameter prefix used in SQLite is : and not @, please write your SQL accordingly or define a provider definition for SQLite.

  :::

- `Firebird-2.1` (aliased to `Firebird-2.1`) - Firebird Server, provider V2.1.0.0 in framework .NET V2.0

- `SybaseAse-12` - Sybase ASE provider for ASE 12.x

- `SybaseAse-15` - Sybase ASE provider for ASE 15.x

- `SybaseAse-AdoNet2` - Sybase ADO.NET 2.0 provider for ASE 12.x and 15.x

- `Odbc-1.1` - ODBC provider V1.0.5000.0 in framework .NET V1.1

- `Odbc-2.0` - ODBC provider V2.0.0.0 in framework .NET V2

- `Cache-2.0.0.1` (aliased to `InterSystems.Data.CacheClient`) - Cache provider Version 2.0.0.1 in framework .NET V2

- `IfxOdbc` - Informix, ODBC provider in framework .NET V2

- `IfxSQLI-3.0.0.2` - Informix, old native provider

- `IfxDRDA-9.0.0.2` - Informix, IBM.Data.DB2 9.7

:::note

If your exact version of the database provider is not listed, you can pick the general provider name, i.e. `MySql.Data.MySqlClient`, and then perform an assembly redirect in App.config. This will often be sufficient to upgrade to newer versions. As shown below

```xml
<runtime>

  <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">

    <dependentAssembly>
      <assemblyIdentity name="Npgsql"
                        publicKeyToken="5d8b90d52f46fda7"
                        culture="neutral"/>
      <bindingRedirect oldVersion="0.0.0.0-65535.65535.65535.65535
                       newVersion="2.0.0.0"/>

    </dependentAssembly>

  </assemblyBinding>

</runtime>
```

:::

An example using DbProviderFactory is shown below

```csharp
IDbProvider dbProvider = DbProviderFactory.GetDbProvider("System.Data.SqlClient");
```

The default definitions of the providers are contained in the assembly resource `assembly://Spring.Data/Spring.Data.Common/dbproviders.xml`. If the provider you want to use is not provided "out of the box" you can provide additional definitions. To do this follow the format of object definitions defined in the previously mentioned assembly resource.

From Spring 1.3.1 an on you can specify the additional Spring IResource location where additional providers are defined within Spring's XML configuration file. See the next section for an example. Alternatively, you can set the public static property DBPROVIDER_ADDITIONAL_RESOURCE_NAME in `DbProviderFactory` to a Spring resource location. The default value is `file://dbProviders.xml`. (That isn't a typo, there is a difference in case with the name of the embedded resource).

It may happen that the version number of an assembly you have downloaded is different than the one listed above. If it is a point release, i.e. the API hasn't changed in anyway that is material to your application, you should add an assembly redirect of the form shown below.

```xml
<dependentAssembly>
  <assemblyIdentity name="MySql.Data"
                           publicKeyToken="c5687fc88969c44d"
                           culture="neutral"/>
  <bindingRedirect oldVersion="0.0.0.0-65535.65535.65535.65535"
                         newVersion="1.0.10.1"/>
</dependentAssembly>
```

This redirects any reference to an older version of the assembly MySql.Data to the version 1.0.10.1.

## XML based configuration

Creating a DbProvider in Spring's XML configuration file is shown below in the typical case of using it to specify the DbProvider property on an AdoTemplate.

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database">

  <db:provider id="DbProvider"
      provider="System.Data.SqlClient"
      connectionString="Data Source=(local);Database=Spring;User ID=springqa;Password=springqa;Trusted_Connection=False"/>

  <object id="adoTemplate" type="Spring.Data.Core.AdoTemplate, Spring.Data">
    <property name="DbProvider" ref="DbProvider"/>
  </object>

</objects>
```

If you need to register an additional IDbProvider defintions from your own configuration file, set the attribute 'additonalDbProviders' to the IResource location of those definitions. Examples of the format for additional provider definitions can be found within the Spring.Data assembly, location `assembly://Spring.Data/Spring.Data.Common/dbproviders.xml`. Open it up in Visual Studio or Reflector to see the contents of the dbproviders.xml file.

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database">

  <db:additionalProviders resource="assembly://MyAssembly/MyAssembly.MyNamespace/AdditionalProviders.xml"/>

  <db:provider id="DbProvider"
      provider="System.Data.SqlClient"
      connectionString="Data Source=(local);Database=Spring;User ID=springqa;Password=springqa;Trusted_Connection=False"/>


</objects>
```

A custom namespace should be registered in the main application configuration file to use this syntax. This configuration, only for the parsers, is shown below. Additional section handlers are needed to specify the rest of the Spring configuration locations as described in previous chapters.

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core" />
    </sectionGroup>
  </configSections>

  <spring>
    <parsers>
      <parser type="Spring.Data.Config.DatabaseNamespaceParser, Spring.Data" />
    </parsers>
  </spring>

</configuration>
```

## Connection String management

There are a few options available to help manage your connection strings.

The first option is to leverage the Spring property replacement functionality, as described in [Example: The `PropertyPlaceholderConfigurer`](ioc-container/container-extension-points.md#objects-factory-placeholderconfigurer). This lets you insert variable names as placeholders for values in a Spring configuration file. In the following example specific parts of a connection string have been parameterized but you can also use a variable to set the entire connection string.

An example of such a setting is shown below

```xml
<configuration>
  <configSections>
    <sectionGroup name="spring">
      <section name='context' type='Spring.Context.Support.ContextHandler, Spring.Core'/>
    </sectionGroup>

    <section name="databaseSettings" type="System.Configuration.NameValueSectionHandler, System, Version=1.0.5000.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" />

  </configSections>

  <spring>
    <context>
      <resource uri="Aspects.xml" />
      <resource uri="Services.xml" />
      <resource uri="Dao.xml" />
    </context>
  </spring>

  <!-- These properties are referenced in Dao.xml -->
  <databaseSettings>
    <add key="db.datasource" value="(local)" />
    <add key="db.user" value="springqa" />
    <add key="db.password" value="springqa" />
    <add key="db.database" value="Northwind" />
  </databaseSettings>

</configuration>
```

Where `Dao.xml` has a connection string as shown below

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database">

  <db:provider id="DbProvider"
      provider="System.Data.SqlClient"
      connectionString="${db.datasource};Database=${db.database};User ID=${db.user};Password=${db.password};Trusted_Connection=False"/>

  <object id="adoTemplate" type="Spring.Data.Core.AdoTemplate, Spring.Data">
    <property name="DbProvider" ref="DbProvider"/>
  </object>

  <!-- configuration of what values to substitute for ${ } variables listed above -->
  <object name="appConfigPropertyHolder"
          type="Spring.Objects.Factory.Config.PropertyPlaceholderConfigurer, Spring.Core">
    <property name="configSections" value="DatabaseConfiguration"/>
  </object>

</objects>
```

Please refer to the Section [Example: The `PropertyPlaceholderConfigurer`](ioc-container/container-extension-points.md#objects-factory-placeholderconfigurer) for more information.

## Additional IDbProvider implementations {#dbprovider-additional}

Spring provides some convenient implementations of the IDbProvider interface that add addtional behavior on top of the standard implementation.

:::note

These provider implementations do not take into account usage with NHibernate. NHibernate scopes a SessionFactory, where second level caching is managed, to each connection. This [forum thread](https://web.archive.org/web/20100206181840/http://forum.springframework.net/showthread.php?t=4462), contains an implementation of the class LocalDelegatingSessionFactoryObject that will create multiple SessionFactories for each database connection.

:::

### UserCredentialsDbProvider {#dbprovider-usercredentials}

This `UserCredentialsDbProvider` will allow you to change the username and password of a database connection at runtime. The API contains the properties `Username` and `Password` which are used as the default strings representing the user and password in the connection string. You can then change the value of these properties in the connection string by calling the method `SetCredentialsForCurrentThread` and fall back to the default values by calling the method `RemoveCredentialsFromCurrentThread`. You call the `SetCredentialsForCurrentThread` method at runtime, before any data access occurs, to determine which database user should be used for the current user-case. Which user to select is up to you. You may retrieve the user information from an HTTP session for example. Example configuration and usage is shown below

```xml
<object id="DbProvider" type="Spring.Data.Common.UserCredentialsDbProvider, Spring.Data">
  <property name="TargetDbProvider" ref="targetDbProvider"/>
  <property name="Username" value="User ID=defaultName"/>
  <property name="Password" value="Password=defaultPass"/>
</object>

<db:provider id="targetDbProvider" provider="SqlServer-2.0"
    connectionString="Data Source=MARKT60\SQL2005;Database=Spring;Trusted_Connection=False"/>
```

If you use dependency injection to configure a class with a property of the type `IDbProvider`, you will need to downcast to the subtype or you can change your class to have a property of the type `UserCredentialsDbProvider` instead of `IDbProvider`.

```csharp
userCredentialsDbProvider.SetCredentialsForCurrentThread("User ID=springqa", "Password=springqa");
```

`UserCredentialsDbProvider's` has a base class, `DelegatingDbProvider`, and is intended for you to use in your own implementations that delegate calls to a target `IDbProvider` instance. This class in meant to be subclassed with subclasses overriding only those methods, such as `CreateConnection()`, that should not simply delegate to the target `IDbProvider`.

### MultiDelegatingDbProvider {#dbprovider-multidelegating}

There are use-cases in which there will need to be a runtime selection of the database to connect to among many possible candidates. This is often the case where the same schema is installed in separate databases for different clients. The `MultiDelegatingDbProvider` implements the `IDbProvider` interface and provides an abstraction to the multiple databases and can be used in DAO layer such that the DAO layer is unaware of the switching between databases. `MultiDelegatingDbProvider` does its job by looking into thread local storage. This storage location stores the name of the dbProvider that is to be used for processing the request.

`MultiDelegatingDbProvider` is configured using the dictionary property `TargetDbProviders`. The key of this dictionary contains the name of a dbProvider and its value is a dbProvider object. You can also provide this dictionary as a constructor argument. The property `DefaultDbProvider` can be set with the name of the DbProvider to use if no provider name is found in thread local storage

During request processing, once you have determined which target dbProvider should be use, in this example database1ProviderName, you should execute the following code is you are using Spring 1.2 M1 or later

```csharp
// Spring 1.3.0 or later
MultiDelegatingDbProvider.CurrentDbProviderName = "database1ProviderName"

// Spring 1.2 M1 or later
LogicalThreadContext.SetData(MultiDelegatingDbProvider.CURRENT_DBPROVIDER_SLOTNAME, "database1ProviderName")
```

and the following ocde if you are using earlier versions

```csharp
// Prior to Spring 1.2 M1
LogicalThreadContext.SetData("dbProviderName", "database1ProviderName")
```

and then call the data access layer.

:::note

If you do not change the name of the IDbProvider stored in thread local storage during request processing, say in the web tier where a user is identified, then you will always refer to the default provider if the property `DefaultDbProvider` has been set. If the `DefaultDbProvider` property has not been set than an InvalidDataAccessApiUsageException will be thrown.

:::

Here is a sample configuration to build up an object definition for `MultiDelegatingDbProvider`.

```xml
<db:provider id="CreditAndDebitsDbProvider"
    provider="System.Data.SqlClient"
    connectionString="Data Source=MARKT60\SQL2005;Initial Catalog=CreditsAndDebits;User ID=springqa; Password=springqa"/>

<db:provider id="CreditDbProvider"
    provider="System.Data.SqlClient"
    connectionString="Data Source=MARKT60\SQL2005;Initial Catalog=Credits;User ID=springqa; Password=springqa"/>

<object id="dbProviderDictionary" type="Spring.Collections.SynchronizedHashtable, Spring.Core">
  <property name="['DbProvider1']" ref="CreditAndDebitsDbProvider"/>
  <property name="['DbProvider2']" ref="CreditDbProvider"/>
</object>

<object id="DbProvider" type="Spring.Data.MultiDelegatingDbProvider, Spring.Data">
  <property name="TargetDbProviders" ref="dbProviderDictionary"/>
  <property name="DefaultDbProvider" value="CreditDbProvider"/>
</object>
```

As seen above, MultidelegatingDbProvider works via a thread local storage mechansims. If you prefer to place the logic to switch databases in a single location, within a single class, then create a subclass MultiDelegatingDbProvider and override the method GetTargetProvider. You can then select which provider to return based on your own implementation that does not involve thread local storage.

:::note

This class is not recommended for usage with NHibernate. NHibernate usage typically involves caches that are scoped at the level of the SessionFactory. If you switch the database that hibernate is pointing to and do not also managed switching the cache, then the cache will end up with results from two different databases - which of course you don't want to have. The helper class contained in this [post](https://web.archive.org/web/20110310020247/http://forum.springframework.net/showthread.php?p=11234#post11234) may help you if you when using NHibernate with multiple databases.

:::
