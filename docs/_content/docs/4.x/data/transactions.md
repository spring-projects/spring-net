---
title: Declarative transactions
description: Put [Transaction] on a method, switch the attribute on, and know the calls it does not cover.
---

Put `[Transaction]` on a method. Spring.NET begins a transaction before the method runs, commits when it returns, and rolls back when it throws:

<<< @/test/Spring/Spring.Documentation.Tests/Data/OrderPlacement.cs#transactions-service{14}[OrderService.cs]

When the product is out of stock, the second statement fails, and the order disappears too. The caller gets the exception.

:::danger[Async methods]
A transaction waits for the `Task` of a method only with `TxScopeTransactionManager`. With another manager, the call throws a `TransactionUsageException`, because the transaction would end before the work is done. An `async void` method is not recognized, and its transaction commits too early. [Spring aspects and async methods](../aspects/async.md#transactions) has the details.
:::

## Switch it on

The attribute does nothing by itself. The container needs a transaction manager, and the element `<tx:attribute-driven>`:

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Data/OrderPlacementConfiguration.cs#transactions-configuration{10,24-26}[ShopConfiguration.cs]

No attribute switches transactions on, so the class imports a small XML file. [Three more methods](#without-xml) do it without one. The file is in the folder `Data` of the project, and [the build copies it](../start/quick-start.md):

<<< @/test/Spring/Spring.Documentation.Tests/Data/transaction-aspect.xml#transactions-aspect[transaction-aspect.xml]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Data/order-placement.xml#transactions-xml{11-13,19}[objects.xml]

:::

::::

Get `IOrderService` from the container, or have it injected. What you get is a proxy that surrounds the calls with the transaction. An `OrderService` that you create with `new` has none.

If the transaction manager is missing, the container doesn't start.

## What is in the transaction

Everything on the same thread that uses the **same `IDbProvider` object**: all `AdoTemplate` calls, also in other objects that the method calls. Outside are:

- another provider object, even with the same connection string
- another thread, so also `Task.Run`
- a connection you open yourself. [Take it from Spring.NET](index.md#use-dapper-ef-core-or-plain-adonet-beside-it) instead.

This is how a transaction of `AdoPlatformTransactionManager` works. That of [`TxScopeTransactionManager`](transaction-managers.md#systemtransactions) is the ambient one of .NET, which goes along with an async method and into its tasks.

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
| Method that returns a `Task` or a `ValueTask` | [With `TxScopeTransactionManager`](../aspects/async.md#transactions); with another manager, the call throws |
| Method that returns an `IAsyncEnumerable<T>` | No: [the call throws](../aspects/async.md#transactions) |
| Other method of a class without an interface | **No.** It runs on the proxy, whose fields are not set |
| `sealed` class without an interface | No: the container doesn't start |

So give a class with transactions an interface. [How proxies work](../aspects/proxies.md) explains the reasons.

When several places have the attribute, one of them counts, with all its settings. Spring.NET looks at the method of the class, the class, the method of the interface and the interface, in this order. A method that isn't `public`, such as an explicit implementation, also takes the attribute of a `public` method with the same name and parameters, and of the class of that method, before that of its own class. This doesn't work for a generic method whose parameters use its type parameters. If one method implements two interfaces that both have the attribute, put it on the class. A class whose only transactional methods implement their interface explicitly gets no transaction when another [auto-proxy creator](../aspects/auto-proxy.md) has wrapped it first.

## Without the attribute

XML can add transactions to classes that you can't or don't want to change:

<<< @/test/Spring/Spring.Documentation.Tests/Data/transaction-advice.xml#transactions-advice[objects.xml]

`<tx:method>` takes the same [settings](transaction-settings.md) as the attribute. The longest matching name wins. [Pointcuts](../aspects/pointcuts.md) has other ways to choose the methods.

## Without XML

Add these methods to the configuration class, in place of `[ImportResource]`:

<<< @/test/Spring/Spring.Documentation.Tests/Data/OrderPlacementTests.cs#transactions-without-xml[ShopConfiguration.cs]

Keep them in the class that has the transaction manager. `AutoProxy()` makes the container create this class early, before it can inject anything into it, so don't use `[Autowired]` in the same class. With [NHibernate](nhibernate.md), that class needs `[Autowired]`: keep `[ImportResource]` with `<tx:attribute-driven>` there.

## With other aspects

A retry has to be outside of the transaction, so that each attempt has one of its own. [Transactions and other aspects](../aspects/auto-proxy.md#transactions-and-other-aspects) shows how.
