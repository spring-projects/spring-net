---
title: Move from Quartz3 to Quartz4
description: Change the package, the assembly names, the job classes and the triggers.
---

`Spring.Scheduling.Quartz3` stays on Quartz.NET 3 and gets fixes only. `Spring.Scheduling.Quartz4` is for Quartz.NET 4. Move when you want what Quartz.NET 4 has; nothing forces you to do it together with the upgrade to Spring.NET 4.

It needs .NET 10. On .NET Framework, stay on Quartz3.

:::tip[Do you need this package?]
If your jobs are plain classes and your triggers are set up in code, use `AddQuartz` and `AddQuartzHostedService` of [Quartz.NET itself](https://www.quartz-scheduler.net/documentation/quartz-4.x/quick-start.html). This package is for a scheduler, jobs and triggers that are objects of a Spring.NET container.
:::

## 1. Change the package and the assembly name

The namespace stays `Spring.Scheduling.Quartz`. In XML, change the assembly:

```xml title="objects.xml" del={1} ins={2}
<object id="scheduler" type="Spring.Scheduling.Quartz.SchedulerFactoryObject, Spring.Scheduling.Quartz3" />
<object id="scheduler" type="Spring.Scheduling.Quartz.SchedulerFactoryObject, Spring.Scheduling.Quartz4" />
```

## 2. Change the job classes

The method returns a `ValueTask` and gets a `CancellationToken`:

<!-- snippet: quartz4-job title="ReportJob.cs" {6} -->
```csharp title="ReportJob.cs" {6}
public class ReportJob : QuartzJobObject
{
    // Set from the data of the job.
    public string Title { get; set; }

    protected override ValueTask ExecuteInternal(IJobExecutionContext context, CancellationToken cancellationToken) =>
        Reports.Publish(Title, cancellationToken);
}
```
<!-- endsnippet -->

A class that implements `IJob` itself changes in the same way. A job that is `IDisposable` is now disposed after each run.

## 3. Change the triggers and job details

<!-- snippet: quartz4-trigger title="objects.xml" -->
```xml title="objects.xml"
<object id="reportTrigger" type="Spring.Scheduling.Quartz.CronTriggerObject, Spring.Scheduling.Quartz4">
  <property name="JobDetail">
    <object id="reportJob" type="Spring.Scheduling.Quartz.JobDetailObject, Spring.Scheduling.Quartz4">
      <property name="JobType" value="Shop.Scheduling.ReportJob, Shop" />
      <property name="JobDataAsMap">
        <dictionary>
          <entry key="Title" value="Sales" />
        </dictionary>
      </property>
    </object>
  </property>
  <property name="CronExpressionString" value="* * * * * ?" />
</object>
```
<!-- endsnippet -->

| In Quartz3 | In Quartz4 |
|---|---|
| `Name`, `Group` of a trigger | `Key`; without it, the name of the object |
| `JobName`, `JobGroup` of a trigger | `JobDetail`, or `JobKey` |
| `MisfireInstructionName` | `MisfireInstruction`, with the new names below |
| A `JobType` that is not an `IJob` | `MethodInvokingJobDetailFactoryObject`, or a job class |
| `SchedulerFactoryType` | `ConfigureQuartz`, or override `CreateScheduler` |
| `JobSchedulingDataLocation` | The `Quartz.Plugins` package, registered in `ConfigureQuartz` |

| Misfire name in Quartz3 | In Quartz4 |
|---|---|
| `FireOnceNow` | `FireAndProceed` |
| `IgnoreMisfirePolicy` | `IgnoreMisfires` |
| `RescheduleNowWithExistingRepeatCount` | `NowWithExistingCount` |
| `RescheduleNowWithRemainingRepeatCount` | `NowWithRemainingCount` |
| `RescheduleNextWithExistingCount` | `NextWithExistingCount` |
| `RescheduleNextWithRemainingCount` | `NextWithRemainingCount` |

## 4. Change the job store

Skip this if your jobs are kept in memory, which is the default.

- The database schema is new. Run the [migration scripts](https://github.com/quartznet/quartznet/tree/main/database/migrations) of Quartz.NET.
- `DbProvider` needs `QuartzDbProvider` beside it, with the name that Quartz.NET has for the database.
- Job data is stored as JSON. `MethodInvokingJobDetailFactoryObject` puts an object into it that cannot be stored, so it works in memory only. Write a job class instead.

:::caution[Spring transactions]
With Quartz3 and `TxScopeTransactionManager`, jobs were stored in the current Spring.NET transaction. Quartz4 cannot do that yet. If you depend on it, stay on Quartz3.
:::

## 5. Know what behaves differently

- A cron time that falls into the hour skipped by daylight saving time fires when that hour ends.
- `EndTimeUtc` is inclusive: a trigger that ends at a fire time fires once more.
- Cron expressions are read more strictly.
- Your `QuartzProperties` are checked: the scheduler refuses to start with a key it does not know, and with `quartz.serializer.type` set to `binary`.
- A second listener with the same name replaces the first.
- `JobDataMap` and `SchedulerContext` throw a `KeyNotFoundException` for a key that is missing.

The [README of the package](https://github.com/spring-projects/spring-net/blob/main/src/Spring/Spring.Scheduling.Quartz4/README.md) has every detail, and Quartz.NET has a [migration guide](https://www.quartz-scheduler.net/documentation/quartz-4.x/migration-guide.html) of its own.
