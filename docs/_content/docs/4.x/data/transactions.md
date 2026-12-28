---
title: Declarative transactions
description: Put [Transaction] on a method, switch the attribute on, and know the calls it does not cover.
---

Put `[Transaction]` on a method. Spring.NET begins a transaction before the method runs, commits when it returns, and rolls back when it throws:

<!-- snippet: transactions-service title="OrderService.cs" {14} -->
```csharp title="OrderService.cs" {14}
using System.Data;
using Spring.Data.Generic;
using Spring.Transaction.Interceptor;

namespace Shop.Purchases;

public interface IOrderService
{
    void Place(string product);
}

public class OrderService(AdoTemplate ado) : IOrderService
{
    [Transaction]
    public void Place(string product)
    {
        ado.ExecuteNonQuery(CommandType.Text,
            "insert into orders(product) values (:product)", "product", DbType.String, 0, product);

        // Fails when nothing is left: the table has "check (stock >= 0)".
        ado.ExecuteNonQuery(CommandType.Text,
            "update product set stock = stock - 1 where name = :product", "product", DbType.String, 0, product);
    }
}
```
<!-- endsnippet -->

When the product is out of stock, the second statement fails, and the order disappears too. The caller gets the exception.

:::danger[Not on async methods]
A call to a method that returns a `Task` throws a `TransactionUsageException`, because the transaction would end before the work is done. An `async void` method is not recognized, and its transaction commits too early. [Spring aspects and async methods](../aspects/async.md) shows what to do instead.
:::

## Switch it on

The attribute does nothing by itself. The container needs a transaction manager, and the element `<tx:attribute-driven>`:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: transactions-configuration title="ShopConfiguration.cs" {10,24-26} -->
```csharp title="ShopConfiguration.cs" {10,24-26}
using Spring.Context.Attributes;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Purchases;

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class ShopConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=shop.db";
        return provider;
    }

    [ObjectDef]
    public virtual AdoTemplate AdoTemplate() => new(DbProvider());

    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new AdoPlatformTransactionManager(DbProvider());

    [ObjectDef]
    public virtual IOrderService OrderService() => new OrderService(AdoTemplate());
}
```
<!-- endsnippet -->

No attribute switches transactions on, so the class imports a small XML file. [Three more methods](#without-xml) do it without one. The file is in the folder `Data` of the project, and [the build copies it](../start/quick-start.md):

<!-- snippet: transactions-aspect title="transaction-aspect.xml" -->
```xml title="transaction-aspect.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:tx="http://www.springframework.net/tx">

  <tx:attribute-driven transaction-manager="transactionManager" />

</objects>
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: transactions-xml title="objects.xml" {11-13,19} -->
```xml title="objects.xml" {11-13,19}
<objects xmlns="http://www.springframework.net"
         xmlns:db="http://www.springframework.net/database"
         xmlns:tx="http://www.springframework.net/tx">

  <db:provider id="dbProvider" provider="SQLite" connectionString="Data Source=shop.db" />

  <object id="adoTemplate" type="Spring.Data.Generic.AdoTemplate, Spring.Data">
    <property name="DbProvider" ref="dbProvider" />
  </object>

  <object id="transactionManager" type="Spring.Data.Core.AdoPlatformTransactionManager, Spring.Data">
    <property name="DbProvider" ref="dbProvider" />
  </object>

  <object id="orderService" type="Shop.Purchases.OrderService, Shop">
    <constructor-arg ref="adoTemplate" />
  </object>

  <tx:attribute-driven transaction-manager="transactionManager" />

</objects>
```
<!-- endsnippet -->

:::

::::

Get `IOrderService` from the container, or have it injected. What you get is a proxy that surrounds the calls with the transaction. An `OrderService` that you create with `new` has none.

If the transaction manager is missing, the container doesn't start.

## What is in the transaction

Everything on the same thread that uses the **same `IDbProvider` object**: all `AdoTemplate` calls, also in other objects that the method calls. Outside are:

- another provider object, even with the same connection string
- another thread, so also `Task.Run`
- a connection you open yourself. [Take it from Spring.NET](index.md#use-dapper-ef-core-or-plain-adonet-beside-it) instead.

A method with `[Transaction]` that is called inside a transaction joins it. If such an inner method fails and you catch its exception, the outer commit still fails, with an `UnexpectedRollbackException`. [Transaction settings](transaction-settings.md) can change this, and what rolls back.

To roll back without an exception, call `TransactionInterceptor.CurrentTransactionStatus.SetRollbackOnly()`. If the method joined a transaction, the caller that began it gets an `UnexpectedRollbackException`.

## Where the attribute works

| Place | Works |
|---|---|
| Public method of a class with an interface | Yes |
| Class | Yes, for the methods that it declares |
| Method that is inherited from a class without the attribute | **No, without an error**: put it on the base class, too. But yes, if your class adds the interface to a method of another assembly that isn't `virtual` and implements no interface there |
| Method of an interface | Yes, unless the class or its method has the attribute, too |
| Interface | Yes, for the methods that it declares, not for those of an interface that it extends |
| Method that implements an interface explicitly | Yes, with the attribute on either of the two methods |
| Method of a generic interface | Yes |
| Interface that is not public, or its methods | No: a warning in the log says so |
| Method that is called through `this` | **No, without an error**: the call doesn't pass the proxy |
| `virtual` method of a class without an interface | Yes |
| Method that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` | No: [the call throws](../aspects/async.md) |
| Other method of a class without an interface | **No.** It runs on the proxy, whose fields are not set |
| `sealed` class without an interface | No: the container doesn't start |

So give a class with transactions an interface. [How proxies work](../aspects/proxies.md) explains the reasons.

When several places have the attribute, one of them counts, with all its settings. Spring.NET looks at the method of the class, the class, the method of the interface and the interface, in this order. A method that isn't `public`, such as an explicit implementation, also takes the attribute of a `public` method with the same name and parameters, and of the class of that method, before that of its own class. This doesn't work for a generic method whose parameters use its type parameters. If one method implements two interfaces that both have the attribute, put it on the class. A class whose only transactional methods implement their interface explicitly gets no transaction when another [auto-proxy creator](../aspects/auto-proxy.md) has wrapped it first.

## Without the attribute

XML can add transactions to classes that you can't or don't want to change:

<!-- snippet: transactions-advice title="objects.xml" -->
```xml title="objects.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:aop="http://www.springframework.net/aop"
         xmlns:tx="http://www.springframework.net/tx">

  <object id="stockService" type="Shop.Purchases.StockService, Shop">
    <constructor-arg ref="adoTemplate" />
  </object>

  <tx:advice id="stockTransactions" transaction-manager="transactionManager">
    <tx:attributes>
      <tx:method name="Count*" propagation="Supports" />
      <tx:method name="*" />
    </tx:attributes>
  </tx:advice>

  <object id="stockMethods" type="Spring.Aop.Support.SdkRegularExpressionMethodPointcut, Spring.Aop">
    <property name="Pattern" value="Shop\.Purchases\.StockService\." />
  </object>

  <aop:config>
    <aop:advisor pointcut-ref="stockMethods" advice-ref="stockTransactions" />
  </aop:config>

</objects>
```
<!-- endsnippet -->

`<tx:method>` takes the same [settings](transaction-settings.md) as the attribute. The longest matching name wins. [Pointcuts](../aspects/pointcuts.md) has other ways to choose the methods.

## Without XML

Add these methods to the configuration class, in place of `[ImportResource]`:

<!-- snippet: transactions-without-xml title="ShopConfiguration.cs" -->
```csharp title="ShopConfiguration.cs"
// Does the same as <tx:attribute-driven />, and also applies all other advisors of the container.
[ObjectDef]
public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();

[ObjectDef]
public virtual TransactionInterceptor TransactionInterceptor() => new()
{
    TransactionManager = TransactionManager(),
    TransactionAttributeSource = new AttributesTransactionAttributeSource()
};

[ObjectDef]
public virtual TransactionAttributeSourceAdvisor TransactionAdvisor() => new(TransactionInterceptor());
```
<!-- endsnippet -->

Keep them in the class that has the transaction manager. `AutoProxy()` makes the container create this class early, before it can inject anything into it, so don't use `[Autowired]` in the same class. With [NHibernate](nhibernate.md), that class needs `[Autowired]`: keep `[ImportResource]` with `<tx:attribute-driven>` there.

## With other aspects

A retry has to be outside of the transaction, so that each attempt has one of its own. [Transactions and other aspects](../aspects/auto-proxy.md#transactions-and-other-aspects) shows how.
