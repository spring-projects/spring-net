---
title: Cache in ASP.NET
description: Keep the results of methods in the cache of ASP.NET on .NET Framework.
---

[`AspNetCache`](api:Spring.Caching.AspNetCache) keeps results in the cache of ASP.NET. It is in the package `Spring.Web`.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: web-caching-code title="CachingConfiguration.cs" -->
```csharp title="CachingConfiguration.cs"
[ObjectDef]
public virtual ICache ProductCache() => new AspNetCache
{
    TimeToLive = TimeSpan.FromMinutes(5)
};
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: web-caching-xml title="objects.config" -->
```xml title="objects.config"
<object id="ProductCache" type="Spring.Caching.AspNetCache, Spring.Web">
  <property name="TimeToLive" value="5m" />
</object>
```
<!-- endsnippet -->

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
