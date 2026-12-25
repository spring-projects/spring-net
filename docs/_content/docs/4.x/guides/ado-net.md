---
title: ADO.NET data access
description: Small classes that read Microsoft's Northwind database with AdoTemplate, and how to prepare the database.
---

The example reads Microsoft's Northwind database with `AdoTemplate`. Tests call one class for each kind of query.

## Prepare the database

Start SQL Server and create its databases as in [A transfer in a transaction](transactions.md#prepare-the-database). Then add Northwind:

```sh
docker exec spring-examples wget -q -O /tmp/northwind.sql https://raw.githubusercontent.com/microsoft/sql-server-samples/master/samples/databases/northwind-pubs/instnwnd.sql
docker exec spring-examples /opt/mssql-tools18/bin/sqlcmd -C -U sa -P Spring-Examples-1 -Q "create database Northwind"
docker exec spring-examples /opt/mssql-tools18/bin/sqlcmd -C -U sa -P Spring-Examples-1 -d Northwind -i /tmp/northwind.sql
docker exec spring-examples /opt/mssql-tools18/bin/sqlcmd -C -U sa -P Spring-Examples-1 -d Northwind -Q "create user springqa for login springqa; alter role db_owner add member springqa"
```

In Git Bash, run `export MSYS_NO_PATHCONV=1` first in each new window.

## Run it

```sh
cd examples/Spring/Spring.DataQuickStart
dotnet test
```

```text
Test run summary: Passed!
  total: 14
```

## A query

<!-- snippet: ado-net-dao title="GenericTemplate/QueryForObjectDao.cs" {9-11} -->
```csharp title="GenericTemplate/QueryForObjectDao.cs" {9-11}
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
<!-- endsnippet -->

`CustomerRowMapper` makes a `Customer` from the row. `QueryForObject` throws an exception if there isn't exactly one.

<!-- snippet: ado-net-template+ado-net-object title="ExampleTests.xml" {3} -->
```xml title="ExampleTests.xml" {3}
<object id="adoTemplate" type="Spring.Data.Generic.AdoTemplate, Spring.Data">
  <property name="DbProvider" ref="dbProvider"/>
  <property name="DataReaderWrapperType" value="Spring.Data.Support.NullMappingDataReader, Spring.Data"/>
</object>

<object id="queryForObjectDao" type="Spring.DataQuickStart.Dao.GenericTemplate.QueryForObjectDao, Spring.DataQuickStart">
  <property name="AdoTemplate" ref="adoTemplate"/>
</object>
```
<!-- endsnippet -->

`NullMappingDataReader` turns `NULL` into `""`, so the mapper needs no check.

## What you would write today

A lambda replaces the mapper, and a constructor `AdoDaoSupport`: see [Query with AdoTemplate](../data/queries.md). Skip the folder `Template`: it uses the older `AdoTemplate`, without types.

[Other classes](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.DataQuickStart/src/Spring/Spring.DataQuickStart/DataQuickStart/Dao) call a stored procedure, or handle rows one by one. Only `Template/CustomerDataSetDao.cs` shows a `DataSet`: how to fill it, and write its changes to the database.
