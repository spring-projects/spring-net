---
title: "Introduction to AdoTemplate"
description: "Run code against connections and commands that AdoTemplate opens and closes."
---

<div id="ado-adotemplate-intro"></div>

The class `AdoTemplate` is at the heart of Spring's ADO.NET support. It is based on an Inversion of Control (i.e. callback) design with the central method '`Execute`' handing you a `IDbCommand` instance that has its Connection and Transaction properties set based on the transaction context of the calling code. All resource management is handled by the framework, you only need to focus on dealing with the `IDbCommand` object. The other methods in this class build upon this central 'Execute' method to provide you a quick means to execute common data access scenarios.

There are two implementations of `AdoTemplate`. The one that uses Generics and is in the namespace `Spring.Data.Generic` and the other non-generic version in `Spring.Data`. In either case you create an instance of an `AdoTemplate` by passing it a `IDbProvider` instance as shown below

```csharp
AdoTemplate adoTemplate = new AdoTemplate(dbProvider);
```

`AdoTemplate` is a thread-safe class and as such a single instance can be used for all data access operations in you applications DAOs. `AdoTemplate` implements an `IAdoOperations` interface. Although the `IAdoOperations` interface is more commonly used for testing scenarios you may prefer to code against it instead of the direct class instance.

If you are using the generic version of AdoTemplate you can access the non-generic version via the property ClassicAdoTemplate.

The following two sections show basic usage of the `AdoTemplate` 'Execute' API for .NET 1.1 and 2.0.

## Execute Callback {#ado-execute-callback}

The `Execute` method and its associated callback function/inteface is the basic method upon which all the other methods in `AdoTemplate` delegate their work. If you can not find a suitable 'one-liner' method in `AdoTemplate` for your purpose you can always fall back to the `Execute` method to perform any database operation while benefiting from ADO.NET resource management and transaction enlistment. This is commonly the case when you are using special provider specific features, such as XML or BLOB support.

## Execute Callback in .NET 2.0 {#ado-execute-callback-net2}

In this example a simple query against the 'Northwind' database is done to determine the number of customers who have a particular postal code.

```csharp
public int FindCountWithPostalCode(string postalCode)
{
  return adoTemplate.Execute<int>(delegate(DbCommand command)
         {
             command.CommandText =
                 "select count(*) from Customers where PostalCode = @PostalCode";

             DbParameter p = command.CreateParameter();
             p.ParameterName = "@PostalCode";
             p.Value = postalCode;
             command.Parameters.Add(p);

             return (int)command.ExecuteScalar();

          });

}
```

The `DbCommand` that is passed into the anonymous delegate is already has it Connection property set to the corresponding value of the dbProvider instance used to create the template. Furthermore, the `Transaction` property of the `DbCommand` is set based on the transactional calling context of the code as based on the use of Spring's transaction management features. Also note the feature of anonymous delegates to access the variable 'postalCode' which is defined 'outside' the anonymous delegate implementation. The use of anonymous delegates is a powerful approach since it allows you to write compact data access code. If you find that your callback implementation is getting very long, it may improve code clarity to use an interface based version of the callback function, i.e. an `ICommandCallback` shown below.

As you can see, only the most relevant portions of the data access task at hand need to be coded. (Note that in this simple example you would be better off using AdoTemplate's ExecuteScalar method directly. This method is described in the following sections). As mentioned before, the typical usage scenario for the Execute callback would involve downcasting the passed in `DbCommand` object to access specific provider API features.

There is also an interface based version of the execute method. The signatures for the delegate and interface are shown below

```csharp
public delegate T CommandDelegate<T>(DbCommand command);


public interface ICommandCallback
{
  T DoInCommand<T>(DbCommand command);
}
```

While the delegate version offers the most compact syntax, the interface version allows for reuse. The corresponding method signatures on `Spring.Data.Generic.AdoTemplate` are shown below

```csharp
public class AdoTemplate : AdoAccessor, IAdoOperations
{
   ...

   T Execute<T>(ICommandCallback action);

   T Execute<T>(CommandDelegate<T> del);

   ...
}
```

While it is common for .NET 2.0 ADO.NET provider implementations to inherit from the base class System.Data.Common.DbCommand, that is not a requirement. To accommodate the few that don't, which as of this writing are the latest Oracle (ODP) provider, Postgres, and DB2 for iSeries, two additional execute methods are provided. The only difference is the use of callback and delegate implementations that have IDbCommand and not DbCommand as callback arguments. The following listing shows these methods on AdoTemplate.

```csharp
public class AdoTemplate : AdoAccessor, IAdoOperations
{
   ...

   T Execute<T>(IDbCommandCallback action);

   T Execute<T>(IDbCommandDelegate<T> del);

   ...
}
```

where the signatures for the delegate and interface are shown below

```csharp
public delegate T IDbCommandDelegate<T>(IDbCommand command);


public interface IDbCommandCallback<T>
{
  T DoInCommand(IDbCommand command);
}
```

Internally the `AdoTemplate` implementation delegates to implementations of `IDbCommandCallback` so that the 'lowest common denominator' API is used to have maximum portability. If you accidentally call `Execute<T>(ICommandCallback action)`and the command does not inherit from `DbCommand`, an `InvalidDataAccessApiUsageException` will be thrown.

Depending on how portable you would like your code to be, you can choose among the two callback styles. The one based on `DbCommand` has the advantage of access to the more user friendly `DbParameter` class as compared to `IDbParameter` obtained from `IDbCommand`.

## Execute Callback in .NET 1.1 {#ado-execute-callback-net11}

\>

AdoTemplate differs from its .NET 2.0 generic counterpart in that it exposes the interface `IDbCommand` in its 'Execute' callback methods and delegate as compared to the abstract base class `DbProvider`. Also, since anonymous delegates are not available in .NET 1.1, the typical usage pattern requires you to create a explicitly delegate and/or class that implements the `ICommandCallback` interface. Example code to query In .NET 1.1 the 'Northwind' database is done to determine the number of customers who have a particular postal code is shown below.

```csharp
public virtual int FindCountWithPostalCode(string postalCode)
{
  return (int) AdoTemplate.Execute(new PostalCodeCommandCallback(postalCode));
}
```

and the callback implementation is

```csharp
private class PostalCodeCommandCallback : ICommandCallback
{
    private string cmdText = "select count(*) from Customer where PostalCode = @PostalCode";

    private string postalCode;

    public PostalCodeCommandCallback(string postalCode)
    {
        this.postalCode = postalCode;
    }

    public object DoInCommand(IDbCommand command)
    {
        command.CommandText = cmdText;

        IDbDataParameter p = command.CreateParameter();
        p.ParameterName = "@PostalCode";
        p.Value = postalCode;
        command.Parameters.Add(p);

        return command.ExecuteScalar();

    }
}
```

Note that in this example, one could more easily use AdoTemplate's ExecuteScalar method.

The Execute method has interface and delegate overloads. The signatures for the delegate and interface are shown below

```csharp
public delegate object CommandDelegate(IDbCommand command);

public interface ICommandCallback
{
  object DoInCommand(IDbCommand command);
}
```

The corresponding method signatures on `Spring.Data.AdoTemplate` are shown below

```csharp
public class AdoTemplate : AdoAccessor, IAdoOperations
{
   ...

   object Execute(CommandDelegate del);

   object Execute(ICommandCallback action);

   ...

}
```

Note that you have to cast to the appropriate object type returned from the execute method.

## Quick Guide to AdoTemplate Methods {#ado-template-method-guide}

There are many methods in AdoTemplate so it is easy to feel a bit overwhelmed when taking a look at the SDK documentation. However, after a while you will hopefully find the class 'easy to navigate' with intellisense. Here is a quick categorization of the method names and their associated data access operation. Each method is overloaded to handle common cases of passing in parameter values.

The generic 'catch-all' method

- `Execute` - Allows you to perform any data access operation on a standard DbCommand object. The connection and transaction properties of the DbCommand are already set based on the transactional calling context. There is also an overloaded method that operates on a standard IDbCommand object. This is for those providers that do not inherit from the base class DbCommand.

The following methods mirror those on the DbCommand object.

- `ExecuteNonQuery` - Executes the 'NonQuery' method on a DbCommand, applying provided parameters and returning the number of rows affected.
- `ExecuteScalar` - Executes the 'Scalar' method on a DbCommand, applying provided parameters, and returning the first column of the first row in the result set.

Mapping result sets to objects

- `QueryWithResultSetExtractor` - Execute a query mapping a result set to an object with an implementation of the `IResultSetExtractor` interface.
- `QueryWithResultSetExtractorDelegate` - Same as QueryWithResultSetExtractor but using a `ResultSetExtractorDelegate` to perform result set mapping.
- `QueryWithRowCallback` - Execute a query calling an implementation of `IRowCallback` for each row in the result set.
- `QueryWithRowCallbackDelegate` - Same as QueryWithRowCallback but calling a `RowCallbackDelegate` for each row.
- `QueryWithRowMapper` - Execute a query mapping a result set on a row by row basis with an implementation of the `IRowMapper` interface.
- `QueryWithRowMapperDelegate` - Same as QueryWithRowMapper but using a `RowMapperDelegate` to perform result set row to object mapping.

Mapping result set to a single object

- `QueryForObject` - Execute a query mapping the result set to an object using a `IRowMapper`. Exception is thrown if the query does not return exactly one object.

Query with a callback to create the DbCommand object. These are generally used by the framework itself to support other functionality, such as in the Spring.Data.Objects namespace.

- `QueryWithCommandCreator` - Execute a query with a callback to `IDbCommandCreator` to create a IDbCommand object and using either a IRowMapper or IResultSetExtractor to map the result set to an object. One variation lets multiple result set 'processors' be specified to act on multiple result sets and return output parameters.

DataTable and DataSet operations

- `DataTableCreate` - Create and Fill DataTables
- `DataTableCreateWithParameters` - Create and Fill DataTables using a parameter collection.
- `DataTableFill` - Fill a pre-existing DataTable.
- `DataTableFillWithParameters` - Fill a pre-existing DataTable using parameter collection.
- `DataTableUpdate` - Update the database using the provided DataTable, insert, update, delete SQL.
- `DataTableUpdateWithCommandBuilder` - Update the database using the provided DataTable, select SQL, and parameters.
- `DataSetCreate` - Create and Fill DataSets
- `DataSetCreateWithParameters` - Create and Fill DataTables using a parameter collection.
- `DataSetFill` - Fill a pre-existing DataSet
- `DataSetFillWithParameters` - Fill a pre-existing DataTable using parameter collection.
- `DataSetUpdate` - Update the database using the provided DataSet, insert, update, delete SQL.
- `DataSetUpdateWithCommandBuilder` - Update the database using the provided DataSet, select SQL, and parameters..

:::note

These methods are not currently in the generic version of AdoTemplate but accessible through the property ClassicAdoTemplate.

:::

Parameter Creation utility methods

- `DeriveParameters` - Derive the parameter collection for stored procedures.

In turn each method typically has four overloads, one with no parameters and three for providing parameters. Aside from the DataTable/DataSet operations, the three parameter overloads are of the form shown below

- `MethodName`(CommandType cmdType, string cmdText, *CallbackInterfaceOrDelegate*, *parameter setting arguments*)

The CallbackInterfaceOrDelegate is one of the three types listed previously. The parameters setting arguments are of the form

- `MethodName( ... string parameterName, Enum dbType, int size, object parameterValue`)
- `MethodName( ... IDbParameters parameters)`
- `MethodName( ... ICommandSetter commandSetter)`

The first overload is a convenience method when you only have one parameter to set. The database enumeration is the base class 'Enum' allowing you to pass in any of the provider specific enumerations as well as the common DbType enumeration. This is a trade off of type-safety with provider portability. (Note generic version could be improved to provide type safety...).

The second overload contains a collection of parameters. The data type is Spring's IDbParameters collection class discussed in the following section.

The third overload is a callback interface allowing you to set the parameters (or other properties) of the IDbCommand passed to you by the framework directly.

If you are using .NET 2.0 the delegate versions of the methods are very useful since very compact definitions of database operations can be created that reference variables local to the DAO method. This removes some of the tedium in passing parameters around with interface based versions of the callback functions since they need to be passed into the constructor of the implementing class. The general guideline is to use the delegate when available for functionality that does not need to be shared across multiple DAO classes or methods and use interface based version to reuse the implementation in multiple places. The .NET 2.0 versions make use of generics where appropriate and therefore enhance type-safety.

## Quick Guide to AdoTemplate Properties {#ado-adotemplate-properties-quicguide}

AdoTemplate has the following properties that you can configure

- `LazyInit` - Indicates if the `IAdoExceptionTranslator` should be created on first encounter of an exception from the data provider or when `AdoTemplate` is created. Default is true, i.e. to lazily instantiate.
- `ExceptionTranslator` - Gets or sets the implementation of `IAdoExceptionTranslator` to use. If no custom translator is provided, a default `ErrorCodeExceptionTranslator` is used.
- `DbProvider` - Gets or sets the `IDbProvider` instance to use.
- `DataReaderWrapperType` - Gets or set the System.Type to use to create an instance of `IDataReaderWrapper` for the purpose of providing extended mapping functionality. Spring provides an implementation to use as the basis for a mapping strategy that will map `DBNull` values to default values based on the standard `IDataReader` interface. See the section [custom IDataReader implementations](custom-data-readers.md) for more information.
- `CommandTimeout` - Gets or sets the command timeout for IDbCommands that this `AdoTemplate` executes. Default is 0, indicating to use the database provider's default.
