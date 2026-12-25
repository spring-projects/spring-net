---
title: "Transaction Management"
description: "Use AdoTemplate with the transaction managers of Spring.NET."
---

<div id="ado-transaction-management"></div>

The AdoTemplate is used in conjunction with an implementation of a `IPlatformTransactionManager`, which is Spring's portable transaction management API. This section gives a brief overview of the transaction managers you can use with AdoTemplate and the details of how you can retrieve the connection/transaction ADO.NET objects that are bound to the thread when a transaction starts. Please refer to the section [key abstractions](../transactions/key-abstractions.md) in the chapter on transactions for more comprehensive introduction to transaction management.

To use local transactions, those with only one transactional resource (i.e. the database) you will typically use `AdoPlatformTransactionManager`. If you need to mix Hibernate and ADO.NET data access operations within the same local transaction you should use `HibernatePlatformTransaction` manager which is described more in the section on [ORM transaction management](../orm.md#orm-tx-mgmt).

While it is most common to use Spring's [transaction management features](../transactions/index.md) to avoid the low level management of ADO.NET connection and transaction objects, you can retrieve the connection/transaction pair that was created at the start of a transaction and bound to the current thread. This may be useful for some integration with other data access APIs. The can be done using the utility class ConnectionUtils as shown below.

```csharp
IDbProvider dbProvider = DbProviderFactory.GetDbProvider("System.Data.SqlClient");
ConnectionTxPair connectionTxPairToUse = ConnectionUtils.GetConnectionTxPair(dbProvider);


IDbCommand command = DbProvider.CreateCommand();
command.Connection = connectionTxPairToUse.Connection;
command.Transaction = connectionTxPairToUse.Transaction;
```

It is possible to provide a wrapper around the standard .NET provider interfaces such that you can use the plain ADO.NET API in conjunction with Spring's transaction management features.

If you are using `ServiceDomainPlatformTransactionManager` or `TxScopePlatformTransactionManager` then you can retrieve the currently executing transaction object via the standard .NET APIs.
