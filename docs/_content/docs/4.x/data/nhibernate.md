---
title: NHibernate
description: Let Spring.NET create the session factory, open a session for each transaction, and use it from your classes.
---

With `Spring.Data.NHibernate5`, a transaction opens the NHibernate session, saves the changes at the commit, and closes the session. Your class asks NHibernate for the current one, and has no code of Spring.NET except two attributes:

<<< @/test/Spring/Spring.Documentation.Tests/Data/Hibernate.cs#nhibernate-dao{23,26}[CustomerDao.cs]

When a service calls several such classes, put `[Transaction]` on the service. They then share one session and one transaction.

## Configure it

Add the packages `Spring.Data.NHibernate5` and the driver of your database. NHibernate 5 comes with the first.

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Data/HibernateConfiguration.cs#nhibernate-configuration[HibernateConfiguration.cs]

These are two classes for a reason: the second gets the finished `ISessionFactory` injected. Calling `SessionFactory()` from another `[ObjectDef]` method gives the `LocalSessionFactoryObject`, which is a [factory](../container/factories.md#in-a-configuration-class). [Declarative transactions](transactions.md#switch-it-on) shows the imported file.

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Data/hibernate.xml#nhibernate-xml[objects.xml]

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
| `NotSupported` inside a `TransactionScope` that you opened, with `HibernateTxScopeTransactionManager` | The method stays in your scope. It leaves only the transactions of the manager |

An object that you keep after the transaction can't load anything any more: what NHibernate loads late fails. Load what you need inside.

## SQL beside NHibernate

`AdoTemplate` uses the connection of the session. NHibernate writes late, so call `Flush()` before SQL that must see the changes:

```csharp
sessionFactory.GetCurrentSession().Flush();
```

## Exceptions

At the commit, exceptions of NHibernate become [database exceptions](exceptions.md) of Spring.NET. Inside your method, for example at `Flush()`, this happens only for a class with `[Repository]` that implements an interface, if a `PersistenceExceptionTranslationPostProcessor` is registered as above. Otherwise you get those of NHibernate.

With `HibernateTxScopeTransactionManager`, an error at the commit is an `UnexpectedRollbackException`, whose message does not name the cause. Call `Flush()` at the end of the method to get the error itself.

## One session for several transactions

A `SessionScope` keeps the session open until its end:

<<< @/test/Spring/Spring.Documentation.Tests/Data/HibernateTests.cs#nhibernate-scope

- The session remembers every change to its objects. What you change outside a transaction, or in a `ReadOnly` one, is saved by the next transaction that is not `ReadOnly`. Without such a transaction, it is lost.
- It belongs to one thread, so there must be no `await` inside.
- For ASP.NET on .NET Framework, a module opens one for each request: see [NHibernate on the web](../net-framework/nhibernate-web.md). ASP.NET Core has none.

## Existing code

Classes that use [`HibernateTemplate`](hibernate-template.md) work with the same configuration.
