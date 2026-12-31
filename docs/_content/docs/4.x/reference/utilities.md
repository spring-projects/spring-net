---
title: Small helpers
description: Match paths with wildcards, keep a value for the current thread, and share a fixed number of objects.
---

`Spring.Core` has three helper classes that you can use without a container.

## Match a path

<<< @/test/Spring/Spring.Documentation.Tests/Reference/UtilitiesTests.cs#utilities-path-matcher[Program.cs]

In [`PathMatcher`](api:Spring.Util.PathMatcher), `**` is any number of folders, `*` any part of one name, and `?` one character except a point. `\` and `/` are the same. A pattern of only `*` matches every path. Characters such as `(`, `[` and `+` don't stand for themselves. Upper and lower case matter, unless you pass `true` as the third argument.

:::caution
The match is loose: `orders/*.xml` also matches `archive/orders/1.xml` and `myorders2.xml`. Don't use it to protect files.
:::

## Keep a value for the thread

<<< @/test/Spring/Spring.Documentation.Tests/Reference/UtilitiesTests.cs#utilities-thread-context[Program.cs]

[`LogicalThreadContext`](api:Spring.Threading.LogicalThreadContext) is where Spring.NET keeps the current transaction. A value stays on its thread: the code after an `await` can run on another one, and finds nothing. In new code, use [`AsyncLocal<T>`](https://learn.microsoft.com/dotnet/api/system.threading.asynclocal-1).

If your code keeps values here already, one line at the start of the program makes them follow the `await`:

```csharp title="Program.cs"
Spring.Threading.ThreadStaticStorage.UseAsyncLocal = true;
```

- On .NET Framework, call `LogicalThreadContext.SetStorage(new ThreadStaticStorage())` too. Not in a web application: `Spring.Web` sets a storage of its own.
- The values also flow into tasks that you start and don't wait for. Test the setting with your application.
- It doesn't change which [async methods](../aspects/async.md#transactions) `[Transaction]` refuses.

## Share a few objects

[`SimplePool`](api:Spring.Pool.Support.SimplePool) lends objects that are expensive to create. You tell it how to make one:

<<< @/test/Spring/Spring.Documentation.Tests/Reference/UtilitiesTests.cs#utilities-pool{8,12}[ScannerFactory.cs]

<<< @/test/Spring/Spring.Documentation.Tests/Reference/UtilitiesTests.cs#utilities-pool-use{1}[Program.cs]

- The constructor of the pool creates all three objects.
- `BorrowObject` waits, without a limit, while all three are in use.
- Return every object, or the pool runs empty.
- The pool calls `DestroyObject` for an object that `ValidateObject` rejects, and lends another one. An error of this call is logged.
- If `ActivateObject` or `ValidateObject` throws, `BorrowObject` destroys the object, too, and throws the error.
- If `PassivateObject` throws, `ReturnObject` destroys the object and throws the error.
- An error in `BorrowObject` or `ReturnObject` doesn't cost the pool a place.
- `Close()` calls `DestroyObject` for all objects of the pool, also for those in use.

If the container creates the objects, [Pool objects](../aspects/pooling.md) needs no code for this.
