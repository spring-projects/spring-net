---
title: Connect to a database
description: Name the driver, give the connection string, and what to do about settings, errors, several databases and other drivers.
---

Name the driver, and give it a connection string. Spring.NET contains no driver: add its package to your project.

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Data/Providers.cs#providers-code{7,8}[DatabaseConfiguration.cs]

`AdoTemplate` is the one in the namespace `Spring.Data.Generic`. `DbProviderFactory` is in `Spring.Data.Common`; .NET has a class with the same name in `System.Data.Common`.

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Data/providers.xml#providers-xml{4}[objects.xml]

:::

::::

## Names

These names work on modern .NET and on .NET Framework:

| Database | Name | Package | Parameter in SQL |
|---|---|---|---|
| SQL Server | `MicrosoftSqlServer` | `Microsoft.Data.SqlClient` | `@name` |
| PostgreSQL | `Npgsql` | `Npgsql` | `:name` |
| MySQL | `MySql.Data` | `MySql.Data` | `@name` |
| Oracle | `Oracle` | `Oracle.ManagedDataAccess.Core`; on .NET Framework `Oracle.ManagedDataAccess` | `:name` |
| SQLite | `SQLite` | `System.Data.SQLite.Core` | `:name` |
| Firebird | `Firebird` | `FirebirdSql.Data.FirebirdClient` | `@name` |

The samples in this part use SQLite, so their parameters start with `:`.

.NET Framework knows more names, most of them for old versions of a driver. [Database providers](../reference/providers.md) lists all of them.

## Take the connection string from your settings

In code, read it as you read any other setting, and assign it to `ConnectionString`. In XML, put a placeholder there. This one reads `<connectionStrings>` of `app.config`:

<<< @/test/Spring/Spring.Documentation.Tests/Data/providers-app-config.xml#providers-app-config[objects.xml]

[Read settings](../container/settings.md) has the other sources.

## When it fails

| Exception | Cause |
|---|---|
| `NoSuchObjectDefinitionException` | Unknown name. Upper and lower case matter: `SQLite`, not `Sqlite` |
| `UnsatisfiedDependencyException` that names a type of the driver | The package of the driver is missing |
| `CannotGetAdoConnectionException` | The connection can't be opened. The reason is in `InnerException`. At the start of a transaction it is `CannotCreateTransactionException` |

The first two come when the provider is created. The connection string is not tried before the first use.

## Several databases

Create one provider for each, with its own `AdoTemplate` and [transaction manager](transaction-managers.md).

If the same classes work with one database or another, for example one for each customer, use a provider that chooses:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Providers.cs#providers-multi

- Choose before the transaction starts. It keeps its connection.
- An unknown name uses `DefaultDbProvider`. Without a default, it throws `InvalidDataAccessApiUsageException`.
- The choice belongs to the current thread and can be lost after an `await`. See [LogicalThreadContext](../reference/utilities.md#keep-a-value-for-the-thread).

## Another driver

Describe it in a file `dbProviders.xml` in the current folder, in the format of the [built-in list](https://github.com/spring-projects/spring-net/blob/main/src/Spring/Spring.Data/Data/Common/dbproviders_netcore.xml). To keep the file in another place, write `<db:additionalProviders resource="file://~/my-providers.xml" />` before the first `<db:provider>`.

Spring.NET reads the list once, when the first provider is created. A file that is named later is ignored without an error.
