---
title: "Programmatic transaction management"
description: "Control transactions in code with TransactionTemplate or a transaction manager."
---

<div id="transaction-programmatic"></div>

Spring provides two means of programmatic transaction management:

- Using the `TransactionTemplate`
- Using a `IPlatformTransactionManager` implementation directly

These are located in the Spring.Transaction.Support namespace. If you are going to use programmatic transaction management, the Spring team generally recommends the first approach (i.e. Using the `TransactionTemplate`)

## Using the `TransactionTemplate` {#tx-prog-template}

The TransactionTemplate adopts the same approach as other Spring templates such as `AdoTemplate` and `HibernateTemplate`. It uses a callback approach, to free application code from having to do the boilerplate acquisition and release of resources, and results in code that is intention driven, in that the code that is written focuses solely on what the developer wants to do. Granted that the using construct of System.Transaction alleviates much of this. One key difference with the approach taken with the TransactionTemplate is that a commit is assumed - throwing an exception triggers a rollback instead of using the TransactionScope API to commit or rollback. This also allows for the use of rollback rules, that is a commit can still occur for exceptions of certain types.

:::note

As you will immediately see in the examples that follow, using the `TransactionTemplate` absolutely couples you to Spring's transaction infrastructure and APIs. Whether or not programmatic transaction management is suitable for your development needs is a decision that you will have to make yourself.

:::

Application code that must execute in a transaction context looks like this. You, as an application developer, will write a ITransactionCallback implementation (typically expressed as an anonymous delegate) that will contain all of the code that you need to have execute in the context of a transaction. You will then pass an instance of your custom ITransactionCallback to the Execute(..) method exposed on the TransactionTemplate. Note that the `ITransactionCallback` can be used to return a value:

```csharp
public class SimpleService : IService
{
  private TransactionTemplate transactionTemplate;

  public SimpleService(IPlatformTransactionManager transactionManager)
  {
     AssertUtils.ArgumentNotNull(transactionManager, "transactionManager");
     transactionTemplate = new TransactionTemplate(transactionManager);
  }

  public object SomeServiceMethod()
  {
     return tt.Execute(delegate {
                             UpdateOperation(userId);
                             return ResultOfUpdateOperation2();
                       });
  }
}
```

This code example is specific to .NET 2.0 since it uses anonymous delegates, which provides a particularly elegant means to invoke a callback function as local variables can be referred to inside the delegate, i.e. userId. In this case the `ITransactionStatus` was not exposed in the delegate (delegate can infer the signature to use), but one could also obtain a reference to the `ITransactionStatus` instance and set the `RollbackOnly` property to trigger a rollback - or alternatively throw an exception. This is shown below

```csharp
tt.Execute(delegate(ITransactionStatus status)
{
  try {
    UpdateOperation1();
    UpdateOperation2();
  } catch (SomeBusinessException ex) {
    status.RollbackOnly = true;
  }
  return null;
});
```

If you are using .NET 1.1 then you should provide a normal delegate reference or an instance of a class that implements the `ITransactionCallback` interface. This is shown below

```csharp
tt.Execute(new TransactionRollbackTxCallback(amount));


public class TransactionRollbackTxCallback : ITransactionCallback
{
    private decimal amount;

    public TransactionRollbackTxCallback(decimal amount)
    {
        this.amount = amount
    }

    public object DoInTransaction(ITransactionStatus status)
    {
         adoTemplate.ExecuteNonQuery(CommandType.Text, "insert into dbo.Debits (DebitAmount) VALUES (@amount)", "amount", DbType.Decimal, 0,555);
         // decide you need to rollback...
         status.RollbackOnly = true;
         return null;
    }
}
```

Application classes wishing to use the `TransactionTemplate` must have access to a `IPlatformTransactionManager` (which will typically be supplied to the class via dependency injection). It is easy to unit test such classes with a mock or stub `IPlatformTransactionManager`.

### Specifying transaction settings

Transaction settings such as the propagation mode, the isolation level, the timeout, and so forth can be set on the `TransactionTemplate` either programmatically or in configuration. `TransactionTemplate` instances by default have the default transactional settings. Find below an example of programmatically customizing the transactional settings for a specific `TransactionTemplate`.

```csharp
public class SimpleService : IService
{
  private TransactionTemplate transactionTemplate;

  public SimpleService(IPlatformTransactionManager transactionManager)
  {
     AssertUtils.ArgumentNotNull(transactionManager, "transactionManager");
     transactionTemplate = new TransactionTemplate(transactionManager);

     // the transaction settings can be set here explicitly if so desired

     transactionTemplate.TransactionIsolationLevel = IsolationLevel.ReadUncommitted;
     transactionTemplate.TransactionTimeout = 30;

     // and so forth...
  }

  . . .

}
```

Find below an example of defining a `TransactionTemplate` with some custom transactional settings, using Spring XML configuration. The '`sharedTransactionTemplate`' can then be injected into as many services as are required.

```xml
<object id="sharedTransactionTemplate"
        type="Spring.Transaction.Support.TransactionTemplate, Spring.Data">
  <property name="TransactionIsolationLevel" value="IsolationLevel.ReadUncommitted"/>
  <property name="TransactionTimeout" value="30"/>
</object>
```

Finally, instances of the `TransactionTemplate` class are threadsafe, in that instances do not maintain any conversational state. `TransactionTemplate` instances do however maintain configuration state, so while a number of classes may choose to share a single instance of a `TransactionTemplate`, if a class needed to use a `TransactionTemplate` with different settings (for example, a different isolation level), then two distinct `TransactionTemplate` instances would need to be created and used.

## Using the PlatformTransactionManager {#transaction-programmatic-ptm}

You can also use the PlatformTransactionManager directly to manage your transaction. Simply pass the implementation of the PlatformTransactionManager you're using to your object via a object reference through standard Dependency Injection techniques. Then, using the TransactionDefinition and ITransactionStatus objects, you can initiate transactions, rollback and commit.

```csharp
DefaultTransactionDefinition def = new DefaultTransactionDefinition();
def.PropagationBehavior = TransactionPropagation.Required;

ITransactionStatus status = transactionManager.GetTransaction(def);

try
{
  // execute your business logic here
} catch (Exception e)
{
  transactionManager.Rollback(status);
  throw;
}
transactionManager.Commit(status);
```

Note that a corresponding 'using TransactionManagerScope' class can be modeled to get similar API usage to System.Transactions TransactionScope.
