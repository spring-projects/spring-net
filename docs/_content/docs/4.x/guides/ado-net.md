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

<<< @/examples/Spring/Spring.DataQuickStart/src/Spring/Spring.DataQuickStart/DataQuickStart/Dao/GenericTemplate/QueryForObjectDao.cs#ado-net-dao{9-11}[GenericTemplate/QueryForObjectDao.cs]

`CustomerRowMapper` makes a `Customer` from the row. `QueryForObject` throws an exception if there isn't exactly one.

<<< @/examples/Spring/Spring.DataQuickStart/test/Spring/Spring.DataQuickStart.Tests/DataQuickStart/GenericTemplate/ExampleTests.xml#ado-net-template+ado-net-object{3}[ExampleTests.xml]

`NullMappingDataReader` turns `NULL` into `""`, so the mapper needs no check.

## What you would write today

A lambda replaces the mapper, and a constructor `AdoDaoSupport`: see [Query with AdoTemplate](../data/queries.md). Skip the folder `Template`: it uses the older `AdoTemplate`, without types.

[Other classes](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.DataQuickStart/src/Spring/Spring.DataQuickStart/DataQuickStart/Dao) call a stored procedure, or handle rows one by one. Only `Template/CustomerDataSetDao.cs` shows a `DataSet`: how to fill it, and write its changes to the database.
