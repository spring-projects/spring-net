---
title: "Queries and Lightweight Object Mapping"
description: "Turn the rows of a result into objects with callbacks and mappers."
---

<div id="ado-lightweight-orm"></div>

A common ADO.NET development task is reading in a result set and converting it to a collection of domain objects. The family of QueryWith methods on AdoTemplate help in this task. The responsibility of performing the mapping is given to one of three callback interfaces/delegates that you are responsible for developing. These callback interfaces/delegates are:

- IResultSetExtractor / ResultSetExtractorDelegate - hands you a IDataReader object for you to iterate over and return a result object.
- IRowCallback / RowCallbackDelegate - hands you a IDataReader to process the current row. Returns void and as such is usually stateful in the case of IRowCallback implementations or uses a variable to collect a result that is available to an anonymous delegate.
- IRowMapper / RowMapperDelegate - hands you a IDataReader to process the current row and return an object corresponding to that row.

There are generic versions of the IResultSetExtractor and IRowMapper interfaces/delegates providing you with additional type-safety as compared to the object based method signatures used in the .NET 1.1 implementation.

As usual with callback APIs in Spring.Data, your implementations of these interfaces/delegates are only concerned with the core task at hand - mapping data - while the framework handles iteration of readers and resource management.

Each 'QueryWith' method has 4 overloads to handle common ways to bind parameters to the command text.

The following sections describe in more detail how to use Spring's lightweight object mapping framework.

## ResultSetExtractor {#ado-resultsetextractor}

The ResultSetExtractor gives you control to iterate over the IDataReader returned from the query. You are responsible for iterating through all the result sets and returning a corresponding result object. Implementations of IResultSetExtractor are typically stateless and therefore reusable as long as the implementation doesn't access stateful resources. The framework will close the IDataReader for you.

The interface and delegate signature for ResutSetExtractors is shown below for the generic version in the Spring.Data.Generic namespace

```csharp
public interface IResultSetExtractor<T>
{
  T ExtractData(IDataReader reader);
}

public delegate T ResultSetExtractorDelegate<T>(IDataReader reader);
```

The definition for the non-generic version is shown below

```csharp
public interface IResultSetExtractor
{
    object ExtractData(IDataReader reader);
}

public delegate object ResultSetExtractorDelegate(IDataReader reader);
```

Here is an example taken from the Spring.DataQuickStart. It is a method in a DAO class that inherits from AdoDaoSupport, which has a convenience method 'CreateDbParametersBuilder()'.

```csharp
public virtual IList<string> GetCustomerNameByCountryAndCityWithParamsBuilder(string country, string city)
{

    IDbParametersBuilder builder = CreateDbParametersBuilder();
    builder.Create().Name("Country").Type(DbType.String).Size(15).Value(country);
    builder.Create().Name("City").Type(DbType.String).Size(15).Value(city);
    return AdoTemplate.QueryWithResultSetExtractor(CommandType.Text,
                                                   customerByCountryAndCityCommandText,
                                                   new CustomerNameResultSetExtractor<List<string>>(),
                                                   builder.GetParameters());
}
```

The implementation of the ResultSetExtractor is shown below.

```csharp
internal class CustomerNameResultSetExtractor<T> : IResultSetExtractor<T> where T : IList<string>, new()
{

    public T ExtractData(IDataReader reader)
    {
        T customerList = new T();
        while (reader.Read())
        {
            string contactName = reader.GetString(0);
            customerList.Add(contactName);
        }
        return customerList;
    }
}
```

Internally the implementation of the QueryWithRowCallback and QueryWithRowMapper methods are specializations of the general ResultSetExtractor. For example, the QueryWithRowMapper implementation iterates through the result set, calling the callback method 'MapRow' for each row and collecting the results in an IList. If you have a specific case that is not covered by the QueryWithXXX methods you can subclass AdoTemplate and follow the same implementation pattern to create a new QueryWithXXX method to suit your needs.

## RowCallback {#ado-rowcallback}

The RowCallback is usually a stateful object itself or populates another stateful object that is accessible to the calling code. Here is a sample take from the Data QuickStart

```csharp
public class RowCallbackDao : AdoDaoSupport
{
    private string cmdText = "select ContactName, PostalCode from Customers";

    public virtual IDictionary<string, IList<string>> GetPostalCodeCustomerMapping()
    {
        PostalCodeRowCallback statefullCallback = new PostalCodeRowCallback();
        AdoTemplate.QueryWithRowCallback(CommandType.Text, cmdText,
                                         statefullCallback);

        // Do something with results in stateful callback...
        return statefullCallback.PostalCodeMultimap;
    }

}
```

The PostalCodeRowCallback builds up state which is then retrieved via the property PostalCodeMultimap. The Callback implementation is shown below

```csharp
internal class PostalCodeRowCallback : IRowCallback
{
    private IDictionary<string, IList<string>> postalCodeMultimap =
        new Dictionary<string, IList<string>>();

    public IDictionary<string, IList<string>> PostalCodeMultimap
    {
        get { return postalCodeMultimap; }
    }

    public void ProcessRow(IDataReader reader)
    {
        string contactName = reader.GetString(0);
        string postalCode = reader.GetString(1);
        IList<string> contactNameList;
        if (postalCodeMultimap.ContainsKey(postalCode))
        {
            contactNameList = postalCodeMultimap[postalCode];
        }
        else
        {
            postalCodeMultimap.Add(postalCode, contactNameList = new List<string>());
        }
        contactNameList.Add(contactName);
    }
}
```

## RowMapper {#ado-rowmapper}

The RowMapper lets you focus on just the logic to map a row of your result set to an object. The creation of a IList to store the results and iterating through the IDataReader is handled by the framework. Here is a simple example taken from the Data QuickStart application

```csharp
public class RowMapperDao : AdoDaoSupport
{
    private string cmdText = "select Address, City, CompanyName, ContactName, " +
                         "ContactTitle, Country, Fax, CustomerID, Phone, PostalCode, " +
                         "Region from Customers";


    public virtual IList<Customer> GetCustomers()
    {
        return AdoTemplate.QueryWithRowMapper<Customer>(CommandType.Text, cmdText,
                                              new CustomerRowMapper<Customer>());
    }
}
```

where the implementation of the RowMapper is

```csharp
public class CustomerRowMapper<T> : IRowMapper<T> where T : Customer, new()
{
    public T MapRow(IDataReader dataReader, int rowNum)
    {
        T customer = new T();
        customer.Address = dataReader.GetString(0);
        customer.City = dataReader.GetString(1);
        customer.CompanyName = dataReader.GetString(2);
        customer.ContactName = dataReader.GetString(3);
        customer.ContactTitle = dataReader.GetString(4);
        customer.Country = dataReader.GetString(5);
        customer.Fax = dataReader.GetString(6);
        customer.Id = dataReader.GetString(7);
        customer.Phone = dataReader.GetString(8);
        customer.PostalCode = dataReader.GetString(9);
        customer.Region = dataReader.GetString(10);
        return customer;
    }
}
```

You may also pass in a delegate, which is particularly convenient if the mapping logic is short and you need to access local variables within the mapping logic.

```csharp
public virtual IList<Customer> GetCustomersWithDelegate()
{
    return AdoTemplate.QueryWithRowMapperDelegate<Customer>(CommandType.Text, cmdText,
                delegate(IDataReader dataReader, int rowNum)
                    {
                        Customer customer = new Customer();
                        customer.Address = dataReader.GetString(0);
                        customer.City = dataReader.GetString(1);
                        customer.CompanyName = dataReader.GetString(2);
                        customer.ContactName = dataReader.GetString(3);
                        customer.ContactTitle = dataReader.GetString(4);
                        customer.Country = dataReader.GetString(5);
                        customer.Fax = dataReader.GetString(6);
                        customer.Id = dataReader.GetString(7);
                        customer.Phone = dataReader.GetString(8);
                        customer.PostalCode = dataReader.GetString(9);
                        customer.Region = dataReader.GetString(10);
                        return customer;
                    });
}
```

## Query for a single object {#ado-query-for-single-object}

The QueryForObject method is used when you expect there to be exactly one object returned from the mapping, otherwise a Spring.Dao.IncorrectResultSizeDataAccessException will be thrown. Here is some sample usage taken from the Data QuickStart.

```csharp
public class QueryForObjectDao : AdoDaoSupport
{
    private string cmdText = "select Address, City, CompanyName, ContactName, " +
                 "ContactTitle, Country, Fax, CustomerID, Phone, PostalCode, " +
                 "Region from Customers where ContactName = @ContactName";

    public Customer GetCustomer(string contactName)
    {
        return AdoTemplate.QueryForObject(CommandType.Text, cmdText,
                                          new CustomerRowMapper<Customer>(),
                                          "ContactName", DbType.String, 30, contactName);
    }
}
```

## Query using a CommandCreator {#ado-queyr-commandcreator}

There is a family of overloaded methods that allows you to encapsulate and reuse a particular configuration of a `IDbCommand` object. These methods also allow for access to returned out parameters as well as a method that allows processing of multiple result sets. These methods are used internally to support the classes in the `Spring.Data.Objects` namespace and you may find the API used in that namespace to be more convenient. The family of methods is listed below.

- `object QueryWithCommandCreator(IDbCommandCreator cc, IResultSetExtractor rse)`
- `void QueryWithCommandCreator(IDbCommandCreator cc, IRowCallback rowCallback)`
- `IList QueryWithCommandCreator(IDbCommandCreator cc, IRowMapper rowMapper)`

There is also the same methods with an additional collecting parameter to obtain any output parameters. These are

- `object QueryWithCommandCreator(IDbCommandCreator cc, IResultSetExtractor rse, IDictionary returnedParameters)`
- `void QueryWithCommandCreator(IDbCommandCreator cc, IRowCallback rowCallback, IDictionary returnedParameters)`
- `IList QueryWithCommandCreator(IDbCommandCreator cc, IRowMapper rowMapper, IDictionary returnedParameters)`

The IDbCommandCreator callback interface is shown below

```csharp
public interface IDbCommandCreator
{
    IDbCommand CreateDbCommand();
}
```

The created IDbCommand object is used when performing the QueryWithCommandCreator method.

To process multiple result sets specify a list of named result set processors,( i.e. `IResultSetExtractor`, `IRowCallback`, or `IRowMapper).` This method is shown below

- `IDictionary QueryWithCommandCreator(IDbCommandCreator cc, IList namedResultSetProcessors)`

The list must contain objects of the type `Spring.Data.Support.NamedResultSetProcessor`. This is the class responsible for associating a name with a result set processor. The constructors are listed below.

```csharp
public class NamedResultSetProcessor  {

  public NamedResultSetProcessor(string name, IRowMapper rowMapper) { ... }

  public NamedResultSetProcessor(string name, IRowCallback rowcallback)  { ... }

  public NamedResultSetProcessor(string name, IResultSetExtractor resultSetExtractor) { ... }

  . . .

}
```

The results of the RowMapper or ResultSetExtractor are retrieved by name from the dictionary that is returned. RowCallbacks, being stateless, only have the placeholder text, "ResultSet returned was processed by an IRowCallback" as a value for the name of the RowCallback used as a key. Output and InputOutput parameters can be retrieved by name. If this parameter name is null, then the index of the parameter prefixed with the letter 'P' is a key name, i.e P2, P3, etc.

The namespace Spring.Data.Objects.Generic contains generic versions of these methods. These are listed below

- `T QueryWithCommandCreator<T>(IDbCommandCreator cc, IResultSetExtractor<T> rse)`
- `IList<T> QueryWithCommandCreator<T>(IDbCommandCreator cc, IRowMapper<T> rowMapper)`

and overloads that have an additional collecting parameter to obtain any output parameters.

- `T QueryWithCommandCreator<T>(IDbCommandCreator cc, IResultSetExtractor<T> rse, IDictionary returnedParameters)`
- `IList<T> QueryWithCommandCreator<T>(IDbCommandCreator cc, IRowMapper<T> rowMapper, IDictionary returnedParameters)`

When processing multiple result sets you can specify up to two type safe result set processors.

- `IDictionary QueryWithCommandCreator<T>(IDbCommandCreator cc, IList namedResultSetProcessors)`
- `IDictionary QueryWithCommandCreator<T,U>(IDbCommandCreator cc, IList namedResultSetProcessors)`

The list of result set processors contains either objects of the type Spring.Data.Generic.NamedResultSetProcessor\<T> or Spring.Data.NamedResultSetProcessor. The generic result set processors, NamedResultSetProcessor\<T>, is used to process the first result set in the case of using QueryWithCommandCreator\<T> and to process the first and second result set in the case of using QueryWithCommandCreator\<T,U>. Additional Spring.Data.NamedResultSetProcessors that are listed can be used to process additional result sets. If you specify a RowCallback with NamedResultSetProcessor\<T>, you still need to specify a type parameter (say string) because the RowCallback processor does not return any object. It is up to subclasses of RowCallback to collect state due to processing the result set which is later queried.
