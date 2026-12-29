---
title: SpringAir
description: What the largest Web Forms example shows, and where to look in it.
---

[SpringAir](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/SpringAir) is the Web Forms application of an invented airline: search for a flight, choose one and book it. The build of Spring.NET doesn't compile it.

Its pages are described in the `Web.config` files of their folders, so [each folder has a container of its own](web-forms.md#give-a-folder-its-own-container).

| To see | Look at |
|---|---|
| Settings that all pages share | `standardPage` in `Config/Web.xml` |
| Services with stubs for tests, or with a database | `Config/Test` and `Config/Production` |
| [Data binding](web-forms-data-binding.md) and [results](web-forms-navigation.md) | `Web/BookTrip/TripForm.aspx` and `Web.config` beside it |
| [Validation](web-forms-validation.md) | `Config/Validation.xml` |
| [Localization](web-forms-localization.md), in English and Serbian | `Web/BookTrip/App_LocalResources` |
| Aspects | `Config/Aspects.xml` |

The web project is in `src/SpringAir.Web.2010`, the services and the data access beside it.
