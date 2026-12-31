---
title: Jobs with Quartz 3
description: A program that runs one job every five seconds and another by a cron expression, configured in XML.
---

:::caution[For existing applications]
This example uses `Spring.Scheduling.Quartz3`, which gets only fixes. For new work, read [Schedule jobs with Quartz](../integration/scheduling.md).
:::

The program runs a method of a normal class every five seconds, and a job class three times a minute.

## Run it

```sh
cd examples/Spring/Spring.Scheduling.Quartz.Example/src
dotnet run
```

```text
Spring configuration succeeded, quartz jobs running.
2026-12-25 16:25:38: DoAdminWork called, user name: Gabriel
2026-12-25 16:25:40: ExecuteInternal called, user name: Alexandre, next fire time 2026-12-25 16:26:00 +02:00
```

## A method as a job

<<< @/examples/Spring/Spring.Scheduling.Quartz.Example/src/spring-objects.xml#quartz-method[spring-objects.xml]

If a run takes longer than the interval, the next one starts beside it. `Concurrent` set to `false` prevents that.

## A class as a job

`ExampleJob` derives from `QuartzJobObject`. Quartz creates a new one for each run, and the entries set its properties:

<<< @/examples/Spring/Spring.Scheduling.Quartz.Example/src/spring-objects.xml#quartz-job[spring-objects.xml]

## When they run

A trigger names a job and its times:

<<< @/examples/Spring/Spring.Scheduling.Quartz.Example/src/spring-objects.xml#quartz-triggers[spring-objects.xml]

`simpleTrigger` repeats every `5s`. A `SchedulerFactoryObject` lists both triggers, and starts with the container. When you press return, the program disposes the container, which stops the scheduler.

The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.Scheduling.Quartz.Example). To change to version 4, read [Move from Quartz3 to Quartz4](../upgrade/quartz-3-to-4.md).
