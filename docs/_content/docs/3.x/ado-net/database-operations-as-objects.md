---
title: "Database operations as Objects"
description: "Model queries and stored procedures as reusable objects."
---

<div id="ado-objects"></div>

The `Spring.Data.Objects` and `Spring.Data.Objects.Generic` namespaces contains classes that allow one to access the database in a more object-oriented manner. By way of an example, one can execute queries and get the results back as a list containing business objects with the relational column data mapped to the properties of the business object. One can also execute stored procedures and run update, delete and insert statements.

:::note

There is a view borne from experience acquired in the field amongst some of the Spring developers that the various RDBMS operation classes described below (with the exception of the [StoredProcedure](#ado-storedproc) class) can often be replaced with straight `AdoTemplate` calls... often it is simpler to use and plain easier to read a DAO method that simply calls a method on a `AdoTemplate` direct (as opposed to encapsulating a query as a full-blown class).

It must be stressed however that this is just a *view*... if you feel that you are getting measurable value from using the RDBMS operation classes, feel free to continue using these classes.

:::

## AdoQuery {#ado-adoquery}

`AdoQuery` is a reusable, threadsafe class that encapsulates an SQL query. Subclasses must implement the `NewRowMapper(..)` method to provide a `IRowMapper` instance that can create one object per row obtained from iterating over the `IDataReader` that is created during the execution of the query. The `AdoQuery` class is rarely used directly since the `MappingAdoQuery` subclass provides a much more convenient implementation for mapping rows to .NET classes. Another implementation that extends `AdoQuery` is `MappingadoQueryWithParameters` (See SDK docs for details).

## MappingAdoQuery {#ado-mappingadoquery}

`MappingAdoQuery` is a reusable query in which concrete subclasses must implement the abstract `MapRow(..)` method to convert each row of the supplied `IDataReader` into an object. Find below a brief example of a custom query that maps the data from a relation to an instance of the `Customer` class.

```csharp
public class TestObjectQuery : MappingAdoQuery
{
    private static string sql = "select TestObjectNo, Age, Name from TestObjects";

    public TestObjectQuery(IDbProvider dbProvider)
        : base(dbProvider, sql)
    {
        CommandType = CommandType.Text;
    }

    protected override object MapRow(IDataReader reader, int num)
    {
        TestObject to = new TestObject();
        to.ObjectNumber = reader.GetInt32(0);
        to.Age = reader.GetInt32(1);
        to.Name = reader.GetString(2);
        return to;
    }
}
```

## AdoNonQuery {#ado-adononquery}

The `AdoNonQuery` class encapsulates an IDbCommand 's ExecuteNonQuery method functionality. Like the `AdoQuery` object, an `AdoNonQuery` object is reusable, and like all `AdoOperation` classes, an `AdoNonQuery` can have parameters and is defined in SQL. This class provides two execute methods

- `IDictionary ExecuteNonQuery(params object[] inParameterValues)`
- `IDictionary ExecuteNonQueryByNamedParam(IDictionary inParams)`

This class is concrete. Although it can be subclassed (for example to add a custom update method) it can easily be parameterized by setting SQL and declaring parameters.

```csharp
public class CreateTestObjectNonQuery : AdoNonQuery
{
  private static string sql = "insert into TestObjects(Age,Name) values (@Age,@Name)";

  public CreateTestObjectNonQuery(IDbProvider dbProvider) : base(dbProvider, sql)
  {
    DeclaredParameters.Add("Age", DbType.Int32);
    DeclaredParameters.Add("Name", SqlDbType.NVarChar, 16);
    Compile();
  }

  public void Create(string name, int age)
  {
    ExecuteNonQuery(name, age);
  }

}
```

## Stored Procedure {#ado-storedproc}

The StoredProcedure class is designed to make it as simple as possible to call a stored procedure. It takes advantage of metadata present in the database to look up names of in and out parameters.. This means that you don't have to explicitly declare parameters. You can of course still declare them if you prefer. There are two versions of the StoredProcedure class, one that uses generics and one that doesn't. Using the StoredProcedure class consists of two steps, first defining the in/out parameter and any object mappers and second executing the stored procedure.

The non-generic version of StoredProcedure is in the namespace Spring.Data.Objects. It contains the following methods to execute a stored procedure

- `IDictionary ExecuteScalar(params object[] inParameterValues)`
- `IDictionary ExecuteScalarByNamedParam(IDictionary inParams)`
- `IDictionary ExecuteNonQuery(params object[] inParameterValues)`
- `IDictionary ExecuteNonQueryByNamedParam(IDictionary inParams)`
- `IDictionary Query(params object[] inParameterValues)`
- `IDictionary QueryByNamedParam(IDictionary inParams)`

Each of these methods returns an `IDictionary` that contains the output parameters and/or any results from Spring's object mapping framework. The arguments to these methods can be a variable length argument list, in which case the order must match the parameter order of the stored procedure. If the argument is an IDictionary it contains parameter key/value pairs. Return values from stored procedures are contained under the key "`RETURN_VALUE`".

The standard in/out parameters for the stored procedure can be set programmatically by adding to the parameter collection exposed by the property DeclaredParameters. For each result sets that is returned by the stored procedures you can registering either an `IResultSetExtractor`, `IRowCallback`, or `IRowMapper` by name, which is used later to extract the mapped results from the returned `IDictionary`.

Lets take a look at an example. The following stored procedure class will call the CustOrdersDetail stored procedure in the Northwind database, passing in the OrderID as a stored procedure argument and returning a collection of OrderDetails business objects.

```csharp
public class CustOrdersDetailStoredProc : StoredProcedure
{
    private static string procedureName = "CustOrdersDetail";

    public CustOrdersDetailStoredProc(IDbProvider dbProvider) : base(dbProvider, procedureName)
    {
        DeriveParameters();
        AddRowMapper("orderDetailRowMapper", new OrderDetailRowMapper() );
        Compile();
    }

    public virtual IList GetOrderDetails(int orderid)
    {
        IDictionary outParams = Query(orderid);
        return outParams["orderDetailRowMapper"] as IList;
    }

}
```

The '`DeriveParameters`' method saves you the trouble of having to declare each parameter explicitly. When using `DeriveParameters` is it often common to use the Query method that takes a variable length list of arguments. This assumes additional knowledge on the order of the stored procedure arguments. If you do not want to follow this loose shorthand convention, you can call the method `QueryByNamesParameters` instead passing in a IDictionary of parameter key/value pairs.

:::note

If you would like to have the return value of the stored procedure included in the returned dictionary, pass in `true` as a method parameter to `DeriveParameters()`.

:::

The `StoredProcedure` class is threadsafe once 'compiled', an act which is usually done in the constructor. This sets up the cache of database parameters that can be used on each call to Query or QueryByNamedParam. The implementation of `IRowMapper` that is used to extract the business objects is 'registered' with the class and then later retrieved by name as a fictional output parameter. You may also register `IRowCallback` and `IResultSetExtractor` callback interfaces via the `AddRowCallback` and `AddResultSetExtractor` methods.

The generic version of StoredProcedure is in the namespace Spring.Data.Objects.Generic. It allows you to define up to two generic type parameters that will be used to process result sets returned from the stored procedure. An example is shown below

```csharp
public class CustOrdersDetailStoredProc : StoredProcedure
{
    private static string procedureName = "CustOrdersDetail";

    public CustOrdersDetailStoredProc(IDbProvider dbProvider) : base(dbProvider, procedureName)
    {
        DeriveParameters();
        AddRowMapper("orderDetailRowMapper", new OrderDetailRowMapper<OrderDetails>() );
        Compile();
    }

    public virtual List<OrderDetails> GetOrderDetails(int orderid)
    {

        IDictionary outParams = Query<OrderDetails>(orderid);
        return outParams["orderDetailRowMapper"] as List<OrderDetails>;
    }

}
```

You can find ready to run code demonstrating the StoredProcedure class in the example 'Data Access' that is part of the Spring.NET distribution.
