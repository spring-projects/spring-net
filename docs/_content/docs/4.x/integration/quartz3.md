---
title: Quartz 3 on older runtimes
description: Use Spring.Scheduling.Quartz3 on .NET Framework and on .NET 8 and 9.
---

On .NET Framework, .NET 8 and .NET 9, schedule jobs with the package `Spring.Scheduling.Quartz3`, which is for Quartz.NET 3. It gets fixes only, so on .NET 10 start with [Quartz 4](scheduling.md).

Jobs, triggers and the scheduler are defined as [on that page](scheduling.md), with the differences below. [From Quartz3 to Quartz4](../upgrade/quartz-3-to-4.md) lists the rest.

**The assembly in XML** is `Spring.Scheduling.Quartz3`:

<<< @/test/Spring/Spring.Scheduling.Quartz3.Tests/documentationSamples.xml#quartz3-scheduler[objects.xml]

**A job class** returns a `Task`, and finds the `CancellationToken` in the context:

<<< @/test/Spring/Spring.Scheduling.Quartz3.Tests/Scheduling/Quartz/DocumentationSampleTests.cs#quartz3-job[UploadJob.cs]

**The log of Quartz.NET** needs a logger factory of its own. Without it, you don't see the exception of a job class:

```csharp
Quartz.Logging.LogContext.SetCurrentLogProvider(loggerFactory);
```

## Schedule a job in a transaction

Only Quartz 3 can do this: when `DbProvider` is set on the `SchedulerFactoryObject`, jobs are stored in your database, and a job that you schedule in a Spring.NET [transaction](../data/transactions.md) is rolled back with it.

`DbProvider` alone isn't enough:

- With `AdoPlatformTransactionManager`, the method with the transaction must be synchronous, although the methods of the scheduler return tasks: it [refuses async methods](../aspects/async.md#transactions).
- The transaction manager is `AdoPlatformTransactionManager` with the same `DbProvider` object, or `TxScopeTransactionManager`.
- Create the tables with the script for your database from the [3.x branch of Quartz.NET](https://github.com/quartznet/quartznet/tree/3.x/database/tables).
- Add the package `Quartz.Serialization.Json`, and set `quartz.serializer.type` to `json` in `QuartzProperties`.
- Set `quartz.jobStore.driverDelegateType` there to the class for your database, such as `Quartz.Impl.AdoJobStore.SqlServerDelegate, Quartz`.

To move later, see [Move from Quartz3 to Quartz4](../upgrade/quartz-3-to-4.md).
