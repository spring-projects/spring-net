---
title: "Parameter Management"
description: "Create command parameters with IDbParametersBuilder and IDbParameters."
---

<div id="ado-parameter-management"></div>

A fair amount of the code in ADO.NET applications is related to the creation and population of parameters. The BCL parameter interfaces are very minimal and do not have many convenience methods found in provider implementations such as SqlClient. Even still, with SqlClient, there is a fair amount of verbosity to creating and populating a parameter collection. Spring provides two ways to make this mundane task easier and more portable across providers.

## IDbParametersBuilder {#ado-idbparametersbuilder}

Instead of creating a parameter on one line of code, then setting its type on another and size on another, a builder and parameter interface, `IDbParametersBuilder` and `IDbParameter` respectfully, are provided so that this declaration process can be condensed. The IDbParameter support chaining calls to its methods, in effect a simple language-constrained domain specific language, to be fancy about it. Here is an example of it in use.

```csharp
IDbParametersBuilder builder = CreateDbParametersBuilder();
builder.Create().Name("Country").Type(DbType.String).Size(15).Value(country);
builder.Create().Name("City").Type(DbType.String).Size(15).Value(city);


// now get the IDbParameters collection for use in passing to AdoTemplate methods.


IDbParameters parameters = builder.GetParameters();
```

Please note that `IDbParameters` and `IDbParameter` are not part of the BCL, but part of the Spring.Data.Common namespace. The IDbParameters collection is a frequent argument to the overloaded methods of AdoTemplate.

The parameter prefix, i.e. '@' in Sql Server, is not required to be added to the parameter name. The DbProvider is aware of this metadata and AdoTemplate will add it automatically if required before execution.

An additional feature of the IDbParametersBuilder is to create a Spring FactoryObject that creates IDbParameters for use in the XML configuration file of the IoC container. By leveraging Spring's expression evaluation language, the above lines of code can be taken as text from the XML configuration file and executed. As a result you can externalize your parameter definitions from your code. In combination with abstract object definitions and importing of configuration files your increase the chances of having one code base support multiple database providers just by a change in configuration files.

## IDbParameters {#ado-idbparameters}

This class is similar to the parameter collection class you find in provider specific implementations of IDataParameterCollection. It contains a variety of convenience methods to build up a collection of parameters.

Here is an abbreviated listing of the common convenience methods.

- int Add(object parameterValue)
- void AddRange(Array values)
- IDbDataParameter AddWithValue(string name, object parameterValue)
- IDbDataParameter Add(string name, Enum parameterType)
- IDbDataParameter AddOut(string name, Enum parameterType)
- IDbDataParameter AddReturn(string name, Enum parameterType)
- void DeriveParameters(string storedProcedureName)

Here a simple usage example

```csharp
// inside method has has local variable country and city...

IDbParameters parameters = CreateDbParameters();
parameters.AddWithValue("Country", country).DbType = DbType.String;
parameters.Add("City", DbType.String).Value = city;


// now pass on to AdoTemplate methods.
```

The parameter prefix, i.e. '@' in Sql Server, is not required to be added to the parameter name. The DbProvider is aware of this metadata and AdoTemplate will add it automatically if required before execution.

## Parameter names in SQL text

While the use of `IDbParameters` or `IDbParametersBuilder` will remove the need for use to vendor specific parameter prefixes when creating a parameter collection, @User in Sql SqlSerer vs. :User in Oracle, you still need to specify the vendor specific parameter prefix in the SQL Text. Portable SQL in this regard is possible to implement, it is available as a feature in Spring Java. If you would like such a feature, please [raise an issue](http://jira.springsource.org/secure/CreateIssue!default.jspa?pid=10020).
