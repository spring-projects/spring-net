---
title: Cache results
description: Keep the results of methods with attributes, decide how long, and remove what has changed.
---

`[CacheResult]` keeps what a method returned, and answers the next call with the same arguments. `[InvalidateCache]` removes it.

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/CachingTests.cs#caching-attributes{7,10}[Products.cs]

- `ProductCache` is the name of the cache object in the container.
- The key is an [expression](../container/expressions.md) in which `#id` is the argument. The prefix keeps methods that share a cache apart.
- `TimeToLive` takes `30s`, `5m`, `2h` or `1d`.

The attributes must be on the methods of the class. On the interface they do nothing.

## Switch it on

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/CachingTests.cs#caching-configuration[CachingConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/caching.xml#caching-xml[objects.xml]

:::

::::

## Choose the cache

`NonExpiringCache` ignores `TimeToLive` and grows without a limit: use it for a few fixed values. `AspNetCache` is for [web applications on .NET Framework](../net-framework/web-caching.md). For everything else, write a class:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/CachingTests.cs#caching-expiring[ExpiringCache.cs]

An expired value stays in memory until its key is rewritten. With many keys, keep the values in the `MemoryCache` of the package `Microsoft.Extensions.Caching.Memory` instead, which removes expired ones while it is used:

- Take version 9 or later. Older ones have no `Keys`.
- Call `Set` without a time when `timeToLive` is zero, which means "for ever" here. `MemoryCache` refuses zero.
- Implement `IDisposable`, and dispose the `MemoryCache` there.

## More attributes

| Attribute | On | Effect |
|---|---|---|
| `[CacheResultItems]` | A method that returns a list | Stores each item under its own key; `#this` is the item |
| `[CacheParameter]` | A parameter | Stores the argument after the call; `#this` is the argument |
| `[InvalidateCache]` without `Keys` | A method | Empties the cache |

Each has a `Condition`. This one doesn't store `null`, which is stored otherwise:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/CachingTests.cs#caching-condition

## Async methods

The cache keeps the result of an async method, not its `Task`:

<<< @/test/Spring/Spring.Documentation.Tests/Aspects/CachingTests.cs#caching-async[RemoteProducts.cs]

- **Only success counts.** The advice waits for the work. When it fails or is cancelled, `[CacheResult]`, `[CacheResultItems]` and `[CacheParameter]` store nothing, and `[InvalidateCache]` removes nothing.
- **`Condition` and `Keys` see the result**, not the `Task`, as with a synchronous method. Both kinds of method can share a key.
- **`ValueTask<T>` works as `Task<T>` does.** A `Task` or `ValueTask` without a result is like `void`: with `[CacheResult]`, the method runs once for each key.
- **Other work isn't stored:** a `Task` that the method returns as `object`, and an `IAsyncEnumerable<T>`. The method runs each time.
- **Don't give the cache `request` or `session` scope.** The advice can use it after the `await`, where there is no current request, and the task then fails although the work succeeded.

[Spring aspects and async methods](async.md#aspects-that-wait) says which thread stores the result.

## Limits

- **Callers share the object.** A change to a cached list changes it for all.
- **Two callers at the same time** both run the method if the value is missing.
- **An old value can come back.** A read that began before a change can store its value after `[InvalidateCache]`. Always set a `TimeToLive`, so that it goes away again.
- **A key that is `null`** throws an `ArgumentNullException`.
- **Calls inside the class** [don't pass the cache](proxies.md#calls-to-self).
