---
title: What differs on modern .NET
description: Provider names, ambient state, distributed transactions, MSMQ and the other places where the same configuration behaves differently.
---

Most of Spring.NET behaves the same on .NET Framework and on modern .NET. This page lists where it does not.

## Database providers

These names mean the same on both. Each stands for the driver in the version that you installed, so one configuration file can serve both:

| Database | Name | Driver package |
|---|---|---|
| SQL Server | `MicrosoftSqlServer` or `Microsoft.Data.SqlClient` | `Microsoft.Data.SqlClient` |
| SQL Server, old driver | `System.Data.SqlClient` | `System.Data.SqlClient`; part of .NET Framework |
| MySQL | `MySql.Data` | `MySql.Data` |
| PostgreSQL | `Npgsql` | `Npgsql`; on .NET Framework up to version 8 |
| SQLite | `SQLite` | `System.Data.SQLite.Core` |
| Firebird | `Firebird` | `FirebirdSql.Data.FirebirdClient` |
| Oracle | `Oracle` | `Oracle.ManagedDataAccess.Core`; on .NET Framework `Oracle.ManagedDataAccess` |

Other names differ:

- A name with a version, such as `SqlServer-2.0` or `Npgsql-2.0`, is unknown on modern .NET.
- `MySql`, `MySql.Data.MySqlClient`, `System.Data.SQLite` and `FirebirdSql.Data.FirebirdClient` ask for an old version of the driver on .NET Framework. Use the name from the table instead.
- `System.Data.OracleClient` is another name for `Oracle` on modern .NET. On .NET Framework it is the old driver of Microsoft.

`Microsoft.Data.SqlClient` encrypts the connection by default. If the server has no trusted certificate, the connection fails: install one, or set `Encrypt` in the connection string knowingly.

ODBC, OLE DB, DB2, Informix and Sybase are not in the list of modern .NET. You can describe a provider yourself in a file `dbProviders.xml` in the current folder, in the format of the [built-in list](https://github.com/spring-projects/spring-net/blob/main/src/Spring/Spring.Data/Data/Common/dbproviders_netcore.xml).

## Ambient state

`LogicalThreadContext` keeps values such as the current transaction. On .NET Framework it uses `CallContext`, on modern .NET a thread-static field. Neither follows an `await`: the code after it can run on another thread, and finds nothing.

If your own code keeps values there, switch to storage that follows the `await`, once, at the start:

```csharp title="Program.cs"
Spring.Threading.ThreadStaticStorage.UseAsyncLocal = true;
```

This exists on modern .NET, and on .NET Framework after `LogicalThreadContext.SetStorage(new ThreadStaticStorage())`. It does not make `[Transaction]` work on [async methods](async.md).

:::caution
The values then also flow into tasks that you start and do not wait for. Test this setting with your application.
:::

## Distributed transactions

`TxScopeTransactionManager` works on modern .NET as long as one connection takes part. When a second one joins, .NET needs the Distributed Transaction Coordinator (MSDTC) of Windows. Modern .NET refuses that with a `NotSupportedException`, unless the application allows it:

```csharp title="Program.cs"
System.Transactions.TransactionManager.ImplicitDistributedTransactions = true;
```

- It works on Windows only.
- Set it once, before the first transaction.
- Spring.NET does not set it for you, and does not test it.

Often the second connection is an accident: two connection strings that differ in one space. Look there first.

`ServiceDomainPlatformTransactionManager` used Enterprise Services, which modern .NET does not have. Use `TxScopeTransactionManager`.

## MSMQ

Treat `Spring.Messaging` as a package for .NET Framework.

It installs on modern .NET, where it uses a community port of `System.Messaging`. Messages with `XmlMessageConverter` can be created there. `BinaryMessageConverter` fails with a `PlatformNotSupportedException`, because .NET no longer has the `BinaryFormatter`. Sending and receiving on modern .NET is not tested.

If you need a queue after the move, use [NMS with ActiveMQ](../../3.x/messaging-activemq.md), or the client library of your broker.

## NHibernate

`Spring.Data.NHibernate5` works. `OpenSessionInViewModule` is missing, because it is a module for ASP.NET on .NET Framework. ASP.NET Core has no replacement for it: a `SessionScope` belongs to one thread, and a request there moves between threads. Open the scope inside a synchronous service method instead.

## Resources

| Protocol | On modern .NET |
|---|---|
| `file://`, `assembly://`, `config://`, `http://`, `https://`, `ftp://` | Same |
| `web://` | Unknown: it belongs to `Spring.Web` |

`file://objects.xml` is relative to the current folder, and `file://~/objects.xml` to the folder of the program. Use the second: a service is started in another folder. On Linux, names of files are case-sensitive.

## Serialization

The exceptions of Spring.NET can still be serialized. In the .NET 10 build, their serialization constructors are marked obsolete with `SYSLIB0051`, as those of .NET are. You notice it only when you derive from such an exception and pass on the constructor.

## .NET 8 and 9

They use the .NET Standard 2.0 builds, which behave as described here. Two packages have no such build: `Spring.Testing.NUnit` and `Spring.Scheduling.Quartz4`.
