---
title: Upgrade from 2.x or older
description: Go to 3.1 first. These packages and behaviours changed on the way.
---

Go to 3.1 before you go to 4.0. It still has the packages that 4.0 removed, except TIBCO EMS, so you can change one thing at a time.

## 1. Raise the target framework

3.1 needs .NET Framework 4.6.2. Use 4.7.2 or later, which 4.0 needs anyway.

## 2. Change the package names

| Before | With 3.1 |
|---|---|
| `Spring.Data.NHibernate…`, `NHibernate3`, `NHibernate4` | `Spring.Data.NHibernate5` |
| `Spring.Web.Conversation.NHibernate3` | `Spring.Web.Conversation.NHibernate5` |
| `Spring.Web.Mvc`, `Mvc3`, `Mvc4` | `Spring.Web.Mvc5` |
| `Spring.Scheduling.Quartz`, `Quartz2` | `Spring.Scheduling.Quartz3` |
| `Spring.Messaging.Ems` | None; 2.0.1 was the last version |

The others kept their names. Assembly names in `type="…"` change with the package.

NHibernate, Quartz.NET and ASP.NET MVC have upgrade guides of their own. Read them first: most of the work is there, not in Spring.NET.

## 3. Correct code that no longer compiles

- Since 2.0, many fields are private. Use the property of the same name.
- Since 2.0, most members marked `[Obsolete]` before it are gone.

## 4. Know what behaves differently

| Since | Change |
|---|---|
| 2.0 | Parameters of Oracle's ODP.NET are bound by name |
| 3.0 | The `<spring>` section in the `Web.config` of a subfolder is ignored, without an error, so list its files in the root. 4.0 reads it again: [a folder can have its own container](../net-framework/web-forms.md#give-a-folder-its-own-container) |
| 3.0.3 | [Logging](logging.md) goes to `Microsoft.Extensions.Logging` |
| 3.1.1 | `Spring.Web.Mvc5` requires `Newtonsoft.Json` 13.0.1. If your application had an older version, it needs a [binding redirect](binding-redirects.md) |
| 3.1.1 | `Spring.Aop` no longer brings `Antlr3.Runtime`. If your code uses that package, reference it yourself |

## 5. From 1.2 or older

- In validation groups, `<v:message>`, `<v:action>` and `<v:property>` come before the validators inside the group. The schema rejects the old order.
- `ContextRegistry.GetContext(name)` throws an exception for a name that is not registered. It used to return `null`.
- `NmsTemplate.Priority` is a `MsgPriority`. It was a `byte`.

[`BreakingChanges.txt`](https://github.com/spring-projects/spring-net/blob/main/BreakingChanges.txt) lists every change back to 1.1.

When everything runs on 3.1, go on with [Upgrade from 3.x to 4.0](3-to-4.md).
