---
title: "Namespaces"
description: "The namespaces of the ADO.NET framework and what each contains."
---

<div id="ado-namespaces"></div>

The ADO.NET framework consists of a few namespaces, namely `Spring.Data`, `Spring.Data.Generic`, `Spring.Data.Common`, `Spring.Data.Support`, and `Spring.Data.Object`.

The `Spring.Data` namespace contains the majority of the classes and interfaces you will deal with on a day to day basis.

The `Spring.Data.Generic` namespaces add generic versions of some classes and interfaces and you will also likely deal with this on a day to day basis if you are using .NET 2.0

The `Spring.Data.Common` namespaces contains Spring's DbProvider abstraction in addition to utility classes for parameter creation.

The `Spring.Data.Object` namespaces contains classes that represent RDBMS queries, updates, and stored procedures as thread safe, reusable objects.

Finally the `Spring.Data.Support` namespace is where you find the `IAdoExceptionTransactor` translation functionality and some utility classes.
