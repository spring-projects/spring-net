---
title: What differs on modern .NET
description: Provider names, distributed transactions, MSMQ and the other places where the same configuration behaves differently.
---

Most of Spring.NET behaves the same on .NET Framework and on modern .NET. This page lists where it does not.

## Database providers

Use a name [from this table](../data/providers.md#names). It means the same on both, so one configuration file can serve both. Names with a version, such as `SqlServer-2.0`, are unknown on modern .NET, and so are ODBC, OLE DB, DB2, Informix and Sybase. You can [describe such a driver yourself](../data/providers.md#another-driver). [Database providers](../reference/providers.md) lists all names.

`Microsoft.Data.SqlClient` encrypts the connection by default. If the server has no trusted certificate, the connection fails: install one, or set `Encrypt` in the connection string knowingly.

## Ambient state

`LogicalThreadContext` keeps values such as the current transaction. On .NET Framework it uses `CallContext`, on modern .NET a thread-static field.

- One thing differs: a message that you send inside a transaction waits for the commit on modern .NET. On .NET Framework, it [leaves at once](../integration/messaging-transactions.md), unless you change the storage.
- Neither follows an `await`. [Keep a value for the thread](../reference/utilities.md#keep-a-value-for-the-thread) has a switch for your own values.

## Distributed transactions

`TxScopeTransactionManager` works on modern .NET as long as one connection takes part. A second one needs a distributed transaction. Modern .NET refuses it unless the program allows it, and it works on Windows only: [Distributed transactions](../data/transaction-managers.md#distributed-transactions).

`ServiceDomainPlatformTransactionManager` used Enterprise Services, which modern .NET does not have. Use `TxScopeTransactionManager`.

## MSMQ

`Spring.Messaging` installs on modern .NET, but isn't tested there. Treat it as a package for .NET Framework.

On modern .NET, it uses a community port of `System.Messaging`. `BinaryMessageConverter` fails with a `PlatformNotSupportedException`, because .NET no longer has the `BinaryFormatter`.

If you need a queue after the move, use [NMS with ActiveMQ](../integration/index.md), or the client library of your broker.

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
