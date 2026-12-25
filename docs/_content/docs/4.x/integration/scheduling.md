---
title: Schedule jobs with Quartz
description: Let Quartz.NET call a method of your objects at a time of day or at an interval.
---

Define a job (what to call), a trigger (when), and a `SchedulerFactoryObject` that gets the trigger. It starts a [Quartz.NET](https://www.quartz-scheduler.net/) scheduler once the container has started, and shuts it down when the container is disposed.

Add the package `Spring.Scheduling.Quartz4`, which comes [with version 4](../start/packages.md). It needs .NET 10; everywhere else, use [Quartz 3](quartz3.md). If your jobs don't need objects of a Spring.NET container, you can do without it: Quartz.NET has `AddQuartz` and `AddQuartzHostedService`.

## Call a method each day

This class has the work to do:

<!-- snippet: scheduling-service title="Exporter.cs" -->
```csharp title="Exporter.cs"
public class Exporter
{
    public void Export() => Console.WriteLine("Orders exported");

    public Task Upload(CancellationToken cancellationToken)
    {
        Console.WriteLine("Orders uploaded");
        return Task.CompletedTask;
    }
}
```
<!-- endsnippet -->

And this calls `Export` each day at 6:00:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: scheduling-configuration title="JobConfiguration.cs" -->
```csharp title="JobConfiguration.cs"
[Configuration]
public class JobConfiguration
{
    [ObjectDef]
    public virtual Exporter Exporter() => new();

    // What to call.
    [ObjectDef]
    public virtual IJobDetail ExportJob()
    {
        var job = new MethodInvokingJobDetailFactoryObject
        {
            Name = "export",
            TargetObject = Exporter(),
            TargetMethod = "Export"
        };
        job.AfterPropertiesSet();
        return (IJobDetail) job.GetObject();
    }

    // When: each day at 6:00.
    [ObjectDef]
    public virtual ITrigger ExportTrigger() => new CronTriggerObject
    {
        CronExpressionString = "0 0 6 * * ?",
        JobDetail = ExportJob()
    };

    [ObjectDef]
    public virtual SchedulerFactoryObject Scheduler() => new()
    {
        Triggers = [ExportTrigger()]
    };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: scheduling-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="exporter" type="Shop.Jobs.Exporter, Shop" />

<object id="exportTrigger" type="Spring.Scheduling.Quartz.CronTriggerObject, Spring.Scheduling.Quartz4">
  <property name="CronExpressionString" value="0 0 6 * * ?" />
  <property name="JobDetail">
    <object id="export" type="Spring.Scheduling.Quartz.MethodInvokingJobDetailFactoryObject, Spring.Scheduling.Quartz4">
      <property name="TargetObject" ref="exporter" />
      <property name="TargetMethod" value="Export" />
    </object>
  </property>
</object>

<object id="scheduler" type="Spring.Scheduling.Quartz.SchedulerFactoryObject, Spring.Scheduling.Quartz4">
  <property name="Triggers" ref="exportTrigger" />
</object>
```
<!-- endsnippet -->

:::

::::

The jobs run as long as the container lives. In a service or a web application, let the [host](../container/host.md) start and stop it.

## Choose the time

| When | Trigger |
|---|---|
| Each day at 6:00 | `CronTriggerObject` with `0 0 6 * * ?` |
| Every 15 minutes, on the quarter hour | `CronTriggerObject` with `0 0/15 * * * ?` |
| Monday to Friday at 18:30 | `CronTriggerObject` with `0 30 18 ? * MON-FRI` |
| On the first of each month at midnight | `CronTriggerObject` with `0 0 0 1 * ?` |
| Every ten minutes, from the start of the application | `SimpleTriggerObject` with `RepeatInterval` |

A cron expression starts with the seconds. Its times are those of the machine, unless you set `TimeZone` on the trigger. For a `SimpleTriggerObject`, `StartDelay` puts off the first run, and `RepeatCount` limits how many follow it.

## Write a job class for asynchronous work

A method called as above must be synchronous: nothing waits for a task that it returns, and nobody sees its failure. For asynchronous work, write a job class:

<!-- snippet: scheduling-job title="UploadJob.cs" {4} -->
```csharp title="UploadJob.cs" {4}
public class UploadJob : QuartzJobObject
{
    // Set from the job data before each run.
    public Exporter Exporter { get; set; }

    protected override async ValueTask ExecuteInternal(
        IJobExecutionContext context, CancellationToken cancellationToken)
        => await Exporter.Upload(cancellationToken);
}
```
<!-- endsnippet -->

Quartz.NET creates a new `UploadJob` for each run. The class therefore needs a constructor without parameters, and gets your objects through the job data: each entry sets the property of that name.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: scheduling-job-configuration title="JobConfiguration.cs" -->
```csharp title="JobConfiguration.cs"
[ObjectDef]
public virtual IJobDetail UploadJob() => new JobDetailObject
{
    JobType = typeof(UploadJob),
    JobDataAsMap = new Hashtable { ["Exporter"] = Exporter() }
};

// Every ten minutes, from the start of the application.
[ObjectDef]
public virtual ITrigger UploadTrigger() => new SimpleTriggerObject
{
    RepeatInterval = TimeSpan.FromMinutes(10),
    JobDetail = UploadJob()
};
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: scheduling-job-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="uploadJob" type="Spring.Scheduling.Quartz.JobDetailObject, Spring.Scheduling.Quartz4">
  <property name="JobType" value="Shop.Jobs.UploadJob, Shop" />
  <property name="JobDataAsMap">
    <dictionary>
      <entry key="Exporter" value-ref="exporter" />
    </dictionary>
  </property>
</object>

<!-- Every ten minutes, from the start of the application. -->
<object id="uploadTrigger" type="Spring.Scheduling.Quartz.SimpleTriggerObject, Spring.Scheduling.Quartz4">
  <property name="RepeatInterval" value="10m" />
  <property name="JobDetail" ref="uploadJob" />
</object>
```
<!-- endsnippet -->

:::

::::

Add the trigger to the `Triggers` of the scheduler.

## What happens when

- **A run takes longer than the interval:** the next one starts beside it. To prevent this, set `Concurrent = false` on the `MethodInvokingJobDetailFactoryObject`, or put `[DisallowConcurrentExecution]` on the job class.
- **A run fails:** the exception is [logged](../container/logging.md) as an error. The next run comes at its time; there is no retry.
- **The application stops during a run:** the run may be cut off. With `WaitForJobsToCompleteOnShutdown = true` on the scheduler, disposing the container waits for it. In XML, also add `depends-on="exporter"` to the scheduler: without it, the container can dispose the object while the job still uses it.
- **The application was down at the time:** the run is lost, because jobs and triggers are kept in memory. Two instances of the application both run each job.

To share jobs between instances or keep them over a restart, let Quartz.NET store them in a database. The [README of the package](https://github.com/spring-projects/spring-net/blob/main/src/Spring/Spring.Scheduling.Quartz4/README.md) shows the settings, and how to reach any other option of Quartz.NET.
