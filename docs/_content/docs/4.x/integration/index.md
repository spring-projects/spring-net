---
title: Choose an integration
description: Find the package and the page for messaging and for scheduled jobs.
---

Spring.NET connects your objects to message brokers and to a job scheduler. Choose by what you talk to:

| You want to | Package | Start here |
|---|---|---|
| Send to and receive from ActiveMQ, or another broker with an NMS provider | `Spring.Messaging.Nms` | [Send messages](send-messages.md), [receive messages](receive-messages.md) |
| Use Microsoft Message Queuing (MSMQ) on Windows | `Spring.Messaging` | [Messages with MSMQ](../../3.x/messaging-msmq.md) |
| Run jobs at a time or at an interval, on .NET 10 | `Spring.Scheduling.Quartz4` | [Schedule jobs](scheduling.md) |
| The same on .NET Framework, .NET 8 or .NET 9 | `Spring.Scheduling.Quartz3` | [Quartz 3](quartz3.md) |

For anything else, use the library of that system directly, and let the container create its objects: see [Create objects with factories](../container/factories.md).
