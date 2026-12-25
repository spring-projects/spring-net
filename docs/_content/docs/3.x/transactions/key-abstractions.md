---
title: "Key Abstractions"
description: "The transaction manager, the transaction definition and the transaction status."
---

<div id="key-abstractions"></div>

The key to the Spring transaction management abstraction is the notion of a *transaction strategy*. A transaction strategy is defined by the `Spring.Transaction.IPlatformTransactionManager` interface, shown below:

```csharp
public interface IPlatformTransactionManager {

  ITransactionStatus GetTransaction( ITransactionDefinition definition );

  void Commit( ITransactionStatus transactionStatus );

  void Rollback( ITransactionStatus transactionStatus );

}
```

This is primarily a 'SPI' (Service Provider Interface), although it can be used Programatically. Note that in keeping with the Spring Framework's philosophy, `IPlatformTransactionManager` is an interface, and can thus be easily mocked or stubbed as necessary. `IPlatformTransactionManager` implementations are defined like any other object in the IoC container. The following implementations are provided

- `AdoPlatformTransactionManager` - local ADO.NET based transactions
- `ServiceDomainPlatformTransactionManager` - distributed transaction manager from Enterprise Services
- `TxScopePlatformTransactionManager` - local/distributed transaction manager from System.Transactions.
- `HibernatePlatformTransactionManager` - local transaction manager for use with NHibernate or mixed ADO.NET/NHibernate data access operations.

Under the covers, the following API calls are made. For the AdoPlatformTransactionManager, Transaction.Begin(), Commit(), Rollback(). ServiceDomainPlatformTransactionManager uses the 'Services without Components' update so that your objects do not need to inherit from ServicedComponent or directly call the Enterprise Services API ServiceDomain.Enter(), Leave; ContextUtil.SetAbort(). TxScopePlatformTransactionManager calls; new TransactionScope(); .Complete(), Dispose(), Transaction.Current.Rollback(). Configuration properties for each transaction manager are specific to the data access technology used. Refer to the API docs for comprehensive information but the examples should give you a good basis for getting started. The HibernatePlatformTransactionManager is described more in the following [section](../orm.md#orm-tx-mgmt) .

The `GetTransaction(..)` method returns a `ITransactionStatus` object, depending on a `ITransactionDefinition` parameters. The returned `ITransactionStatus` might represent a new or existing transaction (if there was a matching transaction in the current call stack - with the implication being that a `ITransactionStatus` is associated with a logical thread of execution.

The `ITransactionDefinition` interface specified

- Isolation: the degree of isolation this transaction has from the work of other transactions. For example, can this transaction see uncommitted writes from other transactions?
- Propagation: normally all code executed within a transaction scope will run in that transaction. However, there are several options specifying behavior if a transactional method is executed when a transaction context already exists: for example, simply continue running in the existing transaction (the common case); or suspending the existing transaction and creating a new transaction.
- Timeout: how long this transaction may run before timing out (and automatically being rolled back by the underlying transaction infrastructure).
- Read-only status: a read-only transaction does not modify any data. Read-only transactions can be a useful optimization in some cases (such as when using NHibernate).

These settings reflect standard transactional concepts. If necessary, please refer to a resource discussing transaction isolation levels and other core transaction concepts because understanding such core concepts is essential to using the Spring Framework or indeed any other transaction management solution.

The `ITransactionStatus` interface provides a simple way for transactional code to control transaction execution and query transaction status.

Regardless of whether you opt for declarative or programmatic transaction management in Spring, defining the correct `IPlatformTransactionManager` implementation is absolutely essential. In good Spring fashion, this important definition typically is made using via Dependency Injection.

`IPlatformTransactionManager` implementations normally require knowledge of the environment in which they work, ADO.NET, NHibernate, etc. The following example shows how a standard ADO.NET based `IPlatformTransactionManager` can be defined.

We must define a Spring `IDbProvider` and then use Spring's `AdoPlatformTransactionManager`, giving it a reference to the `IDbProvider`. For more information on the `IDbProvider` abstraction refer to the next chapter.

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database">

    <db:provider id="DbProvider"
                provider="SqlServer-1.1"
                connectionString="Data Source=(local);Database=Spring;User ID=springqa;Password=springqa;Trusted_Connection=False"/>

    <object id="TransactionManager"
            type="Spring.Data.Core.AdoPlatformTransactionManager, Spring.Data">
        <property name="DbProvider" ref="DbProvider"/>
    </object>

    . . . other object definitions . . .

</objects>
```

We can also use a transaction manager based on System.Transactions just as easily, as shown in the following example

```xml
<object id="TransactionManager"
        type="Spring.Data.Core.TxScopeTransactionManager, Spring.Data">
</object>
```

Similarly for the HibernateTransactionManager as shown in the section on [ORM transaction management](../orm.md#orm-tx-mgmt).

Note that in all these cases, application code will not need to change at all since, dependency injection is a perfect companion to using the strategy pattern. We can now change how transactions are managed merely by changing configuration, even if that change means moving from local to global transactions or vice versa.
