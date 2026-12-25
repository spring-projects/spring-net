---
title: .NET Framework only features
description: Which parts of Spring.NET run on .NET Framework only, and what replaces each on modern .NET.
---

The parts below run on .NET Framework only, because the technology under them does. Spring.NET 4 still supports them, so an application that uses them can stay where it is.

| Here | On modern .NET |
|---|---|
| Web Forms: [setup](web-forms.md), [injection](web-forms-injection.md), [scopes](web-scopes.md), [data binding](web-forms-data-binding.md), [localization](web-forms-localization.md), [navigation](web-forms-navigation.md), [validation](web-forms-validation.md) | [New pages in ASP.NET Core](../upgrade/web-applications.md), over the same services |
| [MVC 5 and Web API 2](mvc5.md) | [Controllers of ASP.NET Core](../upgrade/web-applications.md) |
| [The cache of ASP.NET](web-caching.md) | [A cache class of your own](../aspects/caching.md) |
| [NHibernate sessions for a request or a conversation](nhibernate-web.md) | [NHibernate](../data/nhibernate.md) works. Load what a page needs before you render it |
| [MSMQ](msmq.md) | [Another broker, with NMS](../integration/index.md) |
| [Enterprise Services](enterprise-services.md) | [Another transaction manager](../data/transaction-managers.md) |
| [SpringAir](springair.md), a large example | |

[Packages](../start/packages.md) lists where everything else runs.

## Prepare the way out

Keep services and data access out of the web project, in a library with its own configuration file. The library can then be [built for both](../upgrade/to-modern-dotnet.md), and only the web layer is written again.
