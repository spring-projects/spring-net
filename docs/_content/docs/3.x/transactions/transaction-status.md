---
title: "Transaction lifecycle and status information"
description: "Read the state of the current transaction."
---

You can query the status of the current Spring managed transaction with the class `TransactionSynchronizationManager`. Typical application code should not need to rely on using this class but in some cases it is convenient to receive events around the lifecycle of the transaction, i.e. before committing, after committing. `TransactionSynchronizationManager` provides a method to register a callback object that is informed on all significant stages in the transaction lifecycle. Note that you can register for lifecycle call back information for any of the transaction managers you use, be it NHibernate or local ADO.NET transactions.

The method to register a callback with the `TransactionSynchronizationManager` is

```csharp
public static void RegisterSynchronization( ITransactionSynchronization synchronization )
```

Please refer to the SDK docs for information on other methods in this class.

The `ITransactionSynchronization` interface is

```csharp
public interface ITransactionSynchronization
{

  // Typically used by Spring resource management code
  void Suspend();
  void Resume();

  // Transaction lifeycyle callback methods
  // Typically used by Spring resource management code but maybe useful in certain cases to application code
  void BeforeCommit( bool readOnly );
  void AfterCommit();
  void BeforeCompletion();
  void AfterCompletion( TransactionSynchronizationStatus status );
}
```

The `TransactionSynchronizationStatus` is an enum with the values Committed, Rolledback, and Unknown.
