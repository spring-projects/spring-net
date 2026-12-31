---
title: Cache in ASP.NET
description: Keep the results of methods in the cache of ASP.NET on .NET Framework.
---

[`AspNetCache`](api:Spring.Caching.AspNetCache) keeps results in the cache of ASP.NET. It is in the package `Spring.Web`.

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebCachingTests.cs#web-caching-code[CachingConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/web-caching.xml#web-caching-xml[objects.config]

:::

::::

[Cache results](../aspects/caching.md) shows the attributes that use it, and the aspect that they need.

- `TimeToLive` counts for entries without a time of their own. Without either, an entry has no end.
- With `SlidingExpiration`, the time starts again with each read. A value that is read often then never expires, even if it is outdated. Use it only for values that don't change.
- ASP.NET removes entries early when memory is short, so never keep the only copy of something here.
- Several `AspNetCache` objects don't mix, and `Clear` empties only its own.
- Each process has its own cache, also on a second server.

It works without a web request, for example in a test. The example [Spring.CachingQuickStart](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.CachingQuickStart) has a page to try.

Modern .NET has no such cache: write [a small class](../aspects/caching.md) over `MemoryCache`. The attributes stay as they are.
