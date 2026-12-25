---
title: "Declarative transaction management"
description: "Make methods transactional with attributes or XML configuration."
---

<div id="dtm"></div>

*Most Spring users choose declarative transaction management. It is the option with the least impact on application code, and hence is most consistent with the ideals of a *non-invasive* lightweight container.*

Spring's declarative transaction management is made possible with Spring's aspect-oriented programming (AOP), although, as the transactional aspects code comes with Spring and may be used in a boilerplate fashion, AOP concepts do not generally have to be understood to make effective use of this code.

The approach is to specify transaction behavior (or lack of it) down to the individual method level. It is also possible to mark a transaction for rollback by calling the `SetRollbackOnly()` method within a transaction context if necessary. Some of the highlights of Spring's declarative transaction management are:

- Declarative Transaction management works in any environment. It can work with ADO.NET, System.Transactions, NHibernate etc, with configuration changes only.
- Enables declarative transaction management to be applied to any class, not merely special classes such as those that inherit from ServicedComponent or other infrastructure related base classes.
- Declarative rollback rules. Rollback rules can be control declaratively and allow for only specified exceptions thrown within a transactional context to trigger a rollback
- Spring gives you an opportunity to customize transactional behavior, using AOP. For example if you want to insert custom behavior in the case of a transaction rollback, you can. You can also add arbitrary advice, along with the transactional advice.
- Spring does not support propagation of transaction context across remote calls.

The concept of rollback rules is important: they enable us to specify which exceptions should cause automatic roll back. We specify this declaratively, in configuration, not in code. So, although you can still call `SetRollbackOnly()` on the `ITransactionStatus` object to roll the current transaction back, most often you can specify a rule that MyApplicationException must always result in rollback. This has the significant advantage that business objects do not depend on the transaction infrastructure. For example, they typically don't need to import any Spring transaction APIs or other Spring APIs. However, to rollback the transaction programmatically when using declarative transaction management, use the utility method

```csharp
TransactionInterceptor.CurrentTransactionStatus.SetRollbackOnly();
```

:::note

Prior to Spring.NET 1.2 RC1 the API call would be `TransactionInterceptor.CurrentTransactionStatus.RollbackOnly = true;`

:::

## Understanding Spring's declarative transaction implementation {#tx-understandingimpl}

It is not sufficient to tell you simply to annotate your classes with the `[Transaction]` attribute, add the line (`<tx:attribute-driven/>`) to your configuration, and then expect you to understand how it all works. This section explains the inner workings of the Spring Framework's declarative transaction infrastructure in the event of transaction-related issues.

The most important concepts to grasp with regard to the Spring Framework's declarative transaction support are that this support is enabled via [AOP proxies](../aop/proxying-mechanisms.md), and that the transactional advice is driven by metadata (currently XML- or attribute-based). The combination of AOP with transactional metadata yields an AOP proxy that uses a `TransactionInterceptor` in conjunction with an appropriate `IPlatformTransactionManager` implementation to drive transactions around method invocations.

:::note

Spring AOP is covered in [Aspect Oriented Programming with Spring.NET](../aop/index.md)

:::

Conceptually, calling a method on a transactional proxy looks like this.

![A call goes from the caller through the AOP proxy, the transaction advisor and custom advisors to the target method, and back the same way](../assets/tx.png)

## Example of declarative transaction implementation {#tx-firstexample}

Consider the following interface. The intent is to convey the concepts to you so you can concentrate on the transaction usage and not have to worry about domain specific details.

:::note

A QuickStart application for declarative transaction management is included in the Spring.NET distribution and is decribed [here](../transactions-quickstart.md).

:::

The `ITestObjectManager` is a poor-mans business service layer - the implementation of which will make two DAO calls. Clearly this example is overly simplistic from the service layer perspective as there isn't any business logic at all!. The 'service' interface is shown below.

```csharp
public interface ITestObjectManager
{
  void SaveTwoTestObjects(TestObject to1, TestObject to2);

  void DeleteTwoTestObjects(string name1, string name2);
}
```

The implementation of `ITestObjectManager` is shown below

```csharp
public class TestObjectManager : ITestObjectManager
{

   // Fields/Properties ommited

   [Transaction]
   public void SaveTwoTestObjects(TestObject to1, TestObject to2)
   {
     TestObjectDao.Create(to1.Name, to1.Age);
     TestObjectDao.Create(to2.Name, to1.Age);
   }

   [Transaction]
   public void DeleteTwoTestObjects(string name1, string name2)
   {
     TestObjectDao.Delete(name1);
     TestObjectDao.Delete(name2);
   }
}
```

Note the Transaction attribute on the methods. Other options such as isolation level can also be specified but in this example the default settings are used. However, please note that the mere presence of the Transaction attribute is not enough to actually turn on the transactional behavior - the Transaction attribute is simply metadata that can be consumed by something that is Transaction attribute-aware and that can use the said metadata to configure the appropriate objects with transactional behavior.

The `TestObjectDao` property has basic create update delete and find method for the 'domain' object TestObject. TestObject in turn has simple properties like name and age.

```csharp
public interface ITestObjectDao
{
  void Create(string name, int age);
  void Update(TestObject to);
  void Delete(string name);
  TestObject FindByName(string name);
  IList FindAll();
}
```

The Create and Delete method implementation is shown below. Note that this uses the `AdoTemplate` class discussed in the following chapter. Refer to [Resource synchronization with transactions](resource-synchronization.md) for information on the interaction between Spring's high level persistence integration APIs and transaction management features.

```csharp
public class TestObjectDao : AdoDaoSupport, ITestObjectDao
{
   public void Create(string name, int age)
   {
       AdoTemplate.ExecuteNonQuery(CommandType.Text,
           String.Format("insert into TestObjects(Age, Name) VALUES ({0}, '{1}')",
           age, name));
   }

   public void Delete(string name)
   {
       AdoTemplate.ExecuteNonQuery(CommandType.Text,
           String.Format("delete from TestObjects where Name = '{0}'",
           name));
   }
}
```

The `TestObjectManager` is configured with the DAO objects by standard dependency injection techniques. The client code, which in this case directly asks the Spring IoC container for an instance of `ITestObjectManager`, will receive a transaction proxy with transaction options based on the attribute metadata. Note that typically the `ITestObjectManager` would be set on yet another higher level object via dependency injection, for example a web service.

The client calling code is shown below

```csharp
IApplicationContext ctx =
   new XmlApplicationContext("assembly://Spring.Data.Integration.Tests/Spring.Data/autoDeclarativeServices.xml");

ITestObjectManager mgr = ctx["testObjectManager"] as ITestObjectManager;

TestObject to1 = new TestObject();
to1.Name = "Jack";
to1.Age = 7;

TestObject to2 = new TestObject();
to2.Name = "Jill";
to2.Age = 8;

mgr.SaveTwoTestObjects(to1, to2);

mgr.DeleteTwoTestObjects("Jack", "Jill");
```

The configuration of the object definitions of the DAO and manager classes is shown below.

```xml
<objects xmlns='http://www.springframework.net'
         xmlns:db="http://www.springframework.net/database">

    <db:provider id="DbProvider"
                  provider="SqlServer-1.1"
                  connectionString="Data Source=(local);Database=Spring;User ID=springqa;Password=springqa;Trusted_Connection=False"/>

    <object id="transactionManager"
            type="Spring.Data.Core.AdoPlatformTransactionManager, Spring.Data">

        <property name="DbProvider" ref="DbProvider"/>
    </object>

    <object id="adoTemplate" type="Spring.Data.AdoTemplate, Spring.Data">
        <property name="DbProvider" ref="DbProvider"/>
    </object>

    <object id="testObjectDao" type="Spring.Data.TestObjectDao, Spring.Data.Integration.Tests">
        <property name="AdoTemplate" ref="adoTemplate"/>
    </object>


    <!-- The object that performs multiple data access operations -->
    <object id="testObjectManager" type="Spring.Data.TestObjectManager, Spring.Data.Integration.Tests">
        <property name="TestObjectDao" ref="testObjectDao"/>
    </object>


</objects>
```

This is standard Spring configuration and as such provides you with the flexibility to parameterize your connection string and to easily switch implementations of your DAO objects.

The following section shows how to configure the declarative transactions using Spring's transaction namespace.

## Declarative transactions using the transaction namespace {#tx-namespace}

Spring provides a custom XML schema to simplify the configuration of declarative transaction management. If you would like to perform attribute driven transaction management you first need to register the custom namespace parser for the transaction namespace. This can be done in the application configuration file as shown below

```xml
<?xml version="1.0" encoding="utf-8" ?>
<configuration>

  <configSections>

    <sectionGroup name="spring">
      <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core" />

      <!-- other spring config sections like context, typeAliases, etc not shown for brevity -->

    </sectionGroup>
  </configSections>

  <spring>

    <parsers>
      <parser type="Spring.Data.Config.DatabaseNamespaceParser, Spring.Data" />
      <parser type="Spring.Transaction.Config.TxNamespaceParser, Spring.Data" />
      <parser type="Spring.Aop.Config.AopNamespaceParser, Spring.Aop" />
    </parsers>

   </spring>

  </configSections>
```

Instead of using the XML configuration listed at the end of the previous section (declarativeServices.xml you can use the following. Note that the schemaLocation in the objects element is needed only if you have not installed Spring's schema into the proper VS.NET 2005 location. See the chapter on VS.NET integration for more details.

```xml
<objects xmlns="http://www.springframework.net"
            xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xmlns:tx="http://www.springframework.net/tx"
         xmlns:db="http://www.springframework.net/database"
         xsi:schemaLocation="http://www.springframework.net http://www.springframework.net/schema/objects/spring-objects.xsd
         http://www.springframework.net/schema/tx http://www.springframework.net/schema/tx/spring-tx-1.1.xsd"
         http://www.springframework.net/schema/db http://www.springframework.net/schema/db/spring-database.xsd">

    <db:provider id="DbProvider"
                  provider="SqlServer-1.1"
                  connectionString="Data Source=(local);Database=Spring;User ID=springqa;Password=springqa;Trusted_Connection=False"/>

    <object id="transactionManager"
            type="Spring.Data.Core.AdoPlatformTransactionManager, Spring.Data">

        <property name="DbProvider" ref="DbProvider"/>
    </object>

    <object id="adoTemplate" type="Spring.Data.AdoTemplate, Spring.Data">
        <property name="DbProvider" ref="DbProvider"/>
    </object>

    <object id="testObjectDao" type="Spring.Data.TestObjectDao, Spring.Data.Integration.Tests">
        <property name="AdoTemplate" ref="adoTemplate"/>
    </object>


    <!-- The object that performs multiple data access operations -->
    <object id="testObjectManager"
            type="Spring.Data.TestObjectManager, Spring.Data.Integration.Tests">
        <property name="TestObjectDao" ref="testObjectDao"/>
    </object>


    <tx:attribute-driven transaction-manager="transactionManager"/>

</objects>
```

:::tip

You can actually omit the `'transaction-manager'` attribute in the `<tx:attribute-driven/>` tag if the object name of the `IPlatformTransactionManager` that you want to wire in has the name `'transactionManager'`. If the `PlatformTransactionManager` object that you want to dependency inject has any other name, then you have to be explicit and use the `'transaction-manager'` attribute as in the example above.

:::

The various optional elements of the \<tx:attribute-driven/> tag are summarised in the following table

**`<tx:annotation-driven/>` settings** {#tx-annotation-driven-settings}

| Attribute | Required? | Default | Description |
| --- | --- | --- | --- |
| `transaction-manager` | No | transactionManager | The name of transaction manager to use. Only required if the name of the transaction manager is not `transactionManager`, as in the example above. |
| `proxy-target-type` | No |  | Controls what type of transactional proxies are created for classes annotated with the `[Transaction]` attribute. If "`proxy-target-type`" attribute is set to "`true`", then class-based proxies will be created (proxy inherits from target class, however calls are still delegated to target object via composition. This allows for casting to base class. If "`proxy-target-type`" is "`false`" or if the attribute is omitted, then a pure composition based proxy is created and you can only cast the proxy to implemented interfaces. (See the section entitled [Proxying mechanisms](../aop/proxying-mechanisms.md) for a detailed examination of the different proxy types.) |
| `order` | No |  | Defines the order of the transaction advice that will be applied to objects annotated with `[Transaction]`. More on the rules related to ordering of AOP advice can be found in the AOP chapter (see section [Advice Ordering](../aop/advice.md#aop-advice-ordering)). Note that not specifying any ordering will leave the decision as to what order advice is run in to the AOP subsystem. |

:::note

The "`proxy-target-type`" attribute on the `<tx:attribute-driven/>` element controls what type of transactional proxies are created for classes annotated with the `Transaction` attribute. If "`proxy-target-type`" attribute is set to "`true`", then inheritance-based proxies will be created. If "`proxy-target-type`" is "`false`" or if the attribute is omitted, then composition based proxies will be created. (See the section entitled [Proxying mechanisms](../aop/proxying-mechanisms.md) for a detailed examination of the different proxy types.)

:::

You can also define the transactional semantics you want to apply through the use of a \<tx:advice> definition. This lets you define the transaction metadata such as propagation and isolation level as well as the methods for which that metadata applies external to the code unlike the case of using the transaction attribute. The \<tx:advice> definition creates an instance of a ITransactionAttributeSource during parsing time. Switching to use \<tx:advice> instead of \<tx:attribute-driven/> in the example would look like the following

```xml
<tx:advice id="txAdvice" transaction-manager="transactionManager">
  <tx:attributes>
    <tx:method name="Save*"/>
    <tx:method name="Delete*"/>
  </tx:attributes>
</tx:advice>
```

This says that all methods that start with Save and Delete would have associated with them the default settings of transaction metadata. These default values are listed below..

Here is an example using other elements of the \<tx:method/> definition

```xml
<!-- the transactional advice (i.e. what 'happens'; see the <aop:advisor/> object below) -->
<tx:advice id="txAdvice" transaction-manager="transactionManager">
  <!-- the transactional semantics... -->
  <tx:attributes>
    <!-- all methods starting with 'get' are read-only -->
    <tx:method name="Get*" read-only="true"/>
    <!-- other methods use the default transaction settings (see below) -->
    <tx:method name="*"/>
  </tx:attributes>
</tx:advice>
```

The \<tx:advice/> definition reads as “... all methods on starting with 'Get' are to execute in the context of a read-only transaction, and all other methods are to execute with the default transaction semantics”. The 'transaction-manager' attribute of the \<tx:advice/> tag is set to the name of the PlatformTransactionManager object that is going to actually drive the transactions (in this case the 'transactionManager' object).

You can also use the AOP namespace \<aop:advisor> element to tie together a pointcut and the above defined advice as shown below.

```xml
<object id="serviceOperation" type="Spring.Aop.Support.SdkRegularExpressionMethodPointcut, Spring.Aop">
    <property name="pattern" value="Spring.TxQuickStart.Services.*"/>
</object>

<aop:config>

    <aop:advisor pointcut-ref="serviceOperation" advice-ref="txAdvice"/>

</aop:config>
```

This is assuming that the service layer class, TestObjectManager, in the namespace Spring.TxQuickStart.Services. The \<aop:config/> definition ensures that the transactional advice defined by the 'txAdvice' object actually executes at the appropriate points in the program. First we define a pointcut that matches any operation defined on classes in the Spring.TxQuickStart.Services (you can be more selective in your regular expression). Then we associate the pointcut with the 'txAdvice' using an advisor. In the example, the result indicates that at the execution of a 'SaveTwoTestObjects' and 'DeleteTwoTestObject', the advice defined by 'txAdvice' will be run.

The various transactional settings that can be specified using the \<tx:advice/> tag. The default \<tx:advice/> settings are listed below and are the same as when you use the Transaction attribute.

- The propagation setting is `TransactionPropagation.Required`
- The isolation level is `IsolationLevel.ReadCommitted`
- The transaction is read/write
- The transaction timeout defaults to the default timeout of the underlying transaction system, or none if timeouts are not supported
- EnterpriseServicesInteropOption (.NET 2.0 only with TxScopeTransactionManager) - options between transaction created with System.Transactions and transactions created through COM+
- Any exception will trigger rollback.

These default settings can be changed; the various attributes of the `<tx:method/>` tags that are nested within `<tx:advice/>` and `<tx:attributes/>` tags are summarized below:

**`<tx:method/>` settings** {#tx-method-settings}

| Attribute | Required? | Default | Description |
| --- | --- | --- | --- |
| `name` | Yes |  | The method name(s) with which the transaction attributes are to be associated. The wildcard (\*) character can be used to associate the same transaction attribute settings with a number of methods; for example, `'Get*'`, `'Handle*'`, `'On*Event'`, and so forth. |
| `propagation` | No | Required | The transaction propagation behavior |
| `isolation` | No | ReadCommitted | The transaction isolation level |
| `timeout` | No | -1 | The transaction timeout value (in seconds) |
| `read-only` | No | false | Is this transaction read-only? |
| `EnterpriseServicesInteropOption` | No | None | Interoperability options with COM+ transactions. (.NET 2.0 and TxScopeTransactionManager only) |
| `rollback-for` | No |  | The `Exception(s)` that will trigger rollback; comma-delimited. For example, `'MyProduct.MyBusinessException,ValidationException'` |
| `no-rollback-for` | No |  | The `Exception(s)` that will *not* trigger rollback; comma-delimited. For example, `'MyProduct.MyBusinessException,ValidationException'` |

## Transaction attribute settings {#tx-attributes-settings}

The Transaction attribute is metadata that specifies that a class or method must have transactional semantics. The default Transaction attribute settings are

- The propagation setting is `TransactionPropagation.Required`
- The isolation level is `IsolationLevel.ReadCommitted`
- The transaction is read/write
- The transaction timeout defaults to the default timeout of the underlying transaction system, or none if timeouts are not supported
- EnterpriseServicesInteropOption (.NET 2.0 only with TxScopeTransactionManager) - options between transaction created with System.Transactions and transactions created through COM+
- Any exception will trigger rollback.

The default settings can, of course, be changed; the various properties of the Transaction attribute are summarised in the following table

**Transaction attribute properties** {#tx-attribute-properties}

| Property | Type | Description |
| --- | --- | --- |
| TransactionPropagation | enumeration, `Spring.Transaction.TransactionPropagation` | optional propagation setting. Required, Supports, Mandatory, RequiresNew, NotSupported, Never, Nested |
| Isolation | `System.Data.IsolationLevel` | optional isolation level |
| ReadOnly | boolean | read/write vs. read-only transaction |
| EnterpriseServicesInteropOption | enumeration System.Transactions.EnterpriseServicesInteropOption | Options for interoperability with COM+ transactions (.NET 2.0 and TxScopeTransactionManager only) |
| Timeout | int (in seconds granularity) | the transaction timeout |
| RollbackFor | an array of `Type` objects | an optional array of exception classes that **must cause** rollback |
| NoRollbackFor | an array of `Type` objects | an optional array of exception classes that **must not** cause rollback |

Note that setting the TransactionPropagation to Nested will throw a NestedTransactionNotSupportedException in a case where an actual nested transaction occurs, i.e. not in the case of applying the Nested propagation but in fact no nested calls are made. This will be fixed for the Spring 1.2 release for SqlServer and Oracle which support nested transactions. Also note, that changing of isolation levels on a per-method basis is also scheduled for the Spring 1.2 release since it requires detailed command text metadata for each dbprovider. Please check the forums for news on when this feature will be introduced into the nightly builds.

If you specify an exception type for 'NoRollbackFor' the action taken is to commit the work that has been done in the database up to the point where the exception occurred. The exception is still propagated out to the calling code.

The ReadOnly boolean is a hint to the data access technology to enable read-only optimizations. This currently has no effect in Spring's ADO.NET framework. If you would like to enable read-only optimizations in ADO.NET this is generally done via the 'Mode=Read' or 'Mode=Read-Only" options in the connection string. Check your database provider for more information. In the case of NHibernate the flush mode is set to Never when a new Session is created for the transaction.

Throwing exceptions to indicate failure and assuming success is an easier and less invasive programming model than performing the same task Programatically - ContextUtil.MyTransactionVote or TransactionScope.Complete. The rollback options are a means to influence the outcome of the transaction based on the exception type which adds an extra degree of flexibility.

Having any exception trigger a rollback has similar behavior as applying the AutoComplete attribute available when using .NET Enterprise Services. The difference with AutoComplete is that using AutoComplete is also coupled to the lifetime of the ServicedComponent since it sets ContextUtil.DeactivateOnReturn to true. For a stateless DAO layer this is not an issue but it could be in other scenarios. Spring's transactional aspect does not affect the lifetime of your object.

## Declarative Transactions using AutoProxy {#tx-autoproxy}

if you choose not to use the transaction namespace for declarative transaction management then you can use 'lower level' object definitions to configure declarative transactions. The use of Spring's autoproxy functionality defines criteria to select a collection of objects to create a transactional AOP proxy. There are two AutoProxy classes that you can use, `ObjectNameAutoProxyCreator` and `DefaultAdvisorAutoProxyCreator`. If you are using the new transaction namespace support you do not need to configure these objects as a DefaultAdvisorAutoProxyCreator is created 'under the covers' while parsing the transaction namespace elements

### Creating transactional proxies with ObjectNameAutoProxyCreator {#tx-creating-using-objectnameautoproxycreator}

The ObjectNameAutoProxyCreator is useful when you would like to create transactional proxies for many objects. The definitions for the TransactionInterceptor and associated attributes is done once. When you add new objects to your configuration file that need to be proxies you only need to add them to the list of object referenced in the ObjectNameAutoProxyCreator. Here is an example showing its use. Look in the section that use ProxyFactoryObject for the declaration of the transactionInterceptor.

```xml
<object name="autoProxyCreator"
        type="Spring.Aop.Framework.AutoProxy.ObjectNameAutoProxyCreator, Spring.Aop">

    <property name="InterceptorNames" value="transactionInterceptor"/>
    <property name="ObjectNames">
        <list>
            <idref local="testObjectManager"/>
        </list>
    </property>
</object>
```

### Creating transactional proxies with DefaultAdvisorAutoProxyCreator {#tx-creating-using-defaultadvisorautoproxycreator}

This is not longer a common way to configure declarative transactions but is discussed in the "Classic Spring" appendiex [here](../classic-spring.md#classic-tx-advisor).
