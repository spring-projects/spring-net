---
title: NHibernate
description: Let Spring.NET create the session factory, open a session for each transaction, and use it from your classes.
---

With `Spring.Data.NHibernate5`, a transaction opens the NHibernate session, saves the changes at the commit, and closes the session. Your class asks NHibernate for the current one, and has no code of Spring.NET except two attributes:

<!-- snippet: nhibernate-dao title="CustomerDao.cs" {23,26} -->
```csharp title="CustomerDao.cs" {23,26}
using NHibernate;
using Spring.Stereotype;
using Spring.Transaction.Interceptor;

namespace Shop.Hibernate;

public class Customer
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; }
}

public interface ICustomerDao
{
    void Add(Customer customer);
    Customer ById(int id);
}

[Repository]
public class CustomerDao(ISessionFactory sessionFactory) : ICustomerDao
{
    [Transaction]
    public void Add(Customer customer) => sessionFactory.GetCurrentSession().Save(customer);

    [Transaction(ReadOnly = true)]
    public Customer ById(int id) => sessionFactory.GetCurrentSession().Get<Customer>(id);
}
```
<!-- endsnippet -->

When a service calls several such classes, put `[Transaction]` on the service. They then share one session and one transaction.

## Configure it

Add the packages `Spring.Data.NHibernate5` and the driver of your database. NHibernate 5 comes with the first.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: nhibernate-configuration title="HibernateConfiguration.cs" -->
```csharp title="HibernateConfiguration.cs"
using NHibernate;
using Spring.Context.Attributes;
using Spring.Dao.Attributes;
using Spring.Data.Common;
using Spring.Data.NHibernate;
using Spring.Objects.Factory.Attributes;
using Spring.Transaction;

namespace Shop.Hibernate;

[Configuration]
public class SessionFactoryConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=hibernate.db";
        return provider;
    }

    [ObjectDef]
    public virtual LocalSessionFactoryObject SessionFactory() => new()
    {
        DbProvider = DbProvider(),
        MappingResources = ["file://~/Data/customer.hbm.xml"],
        HibernateProperties = new Dictionary<string, string>
        {
            ["dialect"] = "NHibernate.Dialect.SQLiteDialect",
            ["connection.driver_class"] = "NHibernate.Driver.SQLite20Driver"
        },
        ExposeTransactionAwareSessionFactory = true // for GetCurrentSession()
    };

    // Translates the exceptions of classes with [Repository].
    [ObjectDef]
    public virtual PersistenceExceptionTranslationPostProcessor Translation() => new();
}

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class HibernateConfiguration
{
    [Autowired]
    public IDbProvider DbProvider { get; set; }

    [Autowired]
    public ISessionFactory SessionFactory { get; set; }

    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new HibernateTransactionManager(SessionFactory) { DbProvider = DbProvider };

    [ObjectDef]
    public virtual ICustomerDao CustomerDao() => new CustomerDao(SessionFactory);
}
```
<!-- endsnippet -->

These are two classes for a reason: the second gets the finished `ISessionFactory` injected. Calling `SessionFactory()` from another `[ObjectDef]` method gives the `LocalSessionFactoryObject`, which is a [factory](../container/factories.md#in-a-configuration-class). [Declarative transactions](transactions.md#switch-it-on) shows the imported file.

:::

:::tab[XML]

<!-- snippet: nhibernate-xml title="objects.xml" -->
```xml title="objects.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:db="http://www.springframework.net/database"
         xmlns:tx="http://www.springframework.net/tx">

  <db:provider id="dbProvider" provider="SQLite" connectionString="Data Source=hibernate.db" />

  <object id="sessionFactory" type="Spring.Data.NHibernate.LocalSessionFactoryObject, Spring.Data.NHibernate5">
    <property name="DbProvider" ref="dbProvider" />
    <property name="MappingResources" value="file://~/Data/customer.hbm.xml" />
    <property name="HibernateProperties">
      <dictionary>
        <entry key="dialect" value="NHibernate.Dialect.SQLiteDialect" />
        <entry key="connection.driver_class" value="NHibernate.Driver.SQLite20Driver" />
      </dictionary>
    </property>
    <!-- for GetCurrentSession() -->
    <property name="ExposeTransactionAwareSessionFactory" value="true" />
  </object>

  <object id="transactionManager" type="Spring.Data.NHibernate.HibernateTransactionManager, Spring.Data.NHibernate5">
    <property name="SessionFactory" ref="sessionFactory" />
    <property name="DbProvider" ref="dbProvider" />
  </object>

  <object id="customerDao" type="Shop.Hibernate.CustomerDao, Shop">
    <constructor-arg ref="sessionFactory" />
  </object>

  <!-- Translates the exceptions of classes with [Repository]. -->
  <object type="Spring.Dao.Attributes.PersistenceExceptionTranslationPostProcessor, Spring.Data" />

  <tx:attribute-driven transaction-manager="transactionManager" />

</objects>
```
<!-- endsnippet -->

:::

::::

- `AdoTemplate` is in the transaction if it uses the same `DbProvider` object as the transaction manager. If you leave the property out, the manager takes the one of `LocalSessionFactoryObject`. If that has none either, a warning in the log says that `AdoTemplate` stays outside.
- `ExposeTransactionAwareSessionFactory` makes `GetCurrentSession()` return the session of the transaction.
- The mapping file and the XML files are in the folder `Data` of the project. [Have the build copy them](../start/quick-start.md).
- `dialect` and `connection.driver_class` depend on your database. For SQL Server with the current driver, the class is `NHibernate.Driver.MicrosoftDataSqlClientDriver`.
- `MappingResources` lists mapping files, and `MappingAssemblies` the names of assemblies that contain them. For mapping in code, derive from `LocalSessionFactoryObject` and override `PostProcessConfiguration`.

## Rules for a session

| Situation | What happens |
|---|---|
| `GetCurrentSession()` without a transaction | `HibernateException` |
| Two objects in one transaction | They get the same session |
| `ReadOnly = true` | Changed objects are not saved, without an error. It is no protection: SQL, HQL updates and `Save` with a key from the database (`identity`) still write |
| `[Transaction]` on an async method | `TransactionUsageException`. See [async methods](../aspects/async.md) |
| `Nested` | Doesn't work, as [elsewhere](transaction-settings.md#propagation) |

An object that you keep after the transaction can't load anything any more: what NHibernate loads late fails. Load what you need inside.

## SQL beside NHibernate

`AdoTemplate` uses the connection of the session. NHibernate writes late, so call `Flush()` before SQL that must see the changes:

```csharp
sessionFactory.GetCurrentSession().Flush();
```

## Exceptions

At the commit, exceptions of NHibernate become [database exceptions](exceptions.md) of Spring.NET. Inside your method, for example at `Flush()`, this happens only for a class with `[Repository]`, if a `PersistenceExceptionTranslationPostProcessor` is registered as above. Otherwise you get those of NHibernate.

With `HibernateTxScopeTransactionManager`, an error at the commit is an `UnexpectedRollbackException`, whose message does not name the cause. Call `Flush()` at the end of the method to get the error itself.

## One session for several transactions

A `SessionScope` keeps the session open until its end:

<!-- snippet: nhibernate-scope -->
```csharp
using (new SessionScope(sessionFactory, true))
{
    first = customers.ById(1);
    second = customers.ById(1); // another transaction, but the same session and the same object
}
```
<!-- endsnippet -->

- The session remembers every change to its objects. What you change outside a transaction, or in a `ReadOnly` one, is saved by the next transaction that is not `ReadOnly`. Without such a transaction, it is lost.
- It belongs to one thread, so there must be no `await` inside.
- For ASP.NET on .NET Framework, a module opens one for each request: see [NHibernate on the web](../net-framework/nhibernate-web.md). ASP.NET Core has none.

## Existing code

Classes that use [`HibernateTemplate`](hibernate-template.md) work with the same configuration.
