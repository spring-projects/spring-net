---
title: Test without the container
description: Create the object with new and give it stand-ins for what it needs. Most tests need no more.
---

Create the object with `new`, and pass what it needs. A class that gets its dependencies through the constructor knows nothing of Spring.NET, and neither does its test:

<!-- snippet: unit-tests-stub title="OrderServiceTests.cs" -->
```csharp title="OrderServiceTests.cs"
public class OrderServiceTests
{
    [Test]
    public void ReportsOpenOrders()
    {
        var orders = new OrderService(new TwoOrders());

        Assert.That(orders.Report(), Is.EqualTo("Open orders: pens, paper"));
    }

    private class TwoOrders : IOrderRepository
    {
        public IReadOnlyList<string> OpenOrders() => ["pens", "paper"];
    }
}
```
<!-- endsnippet -->

You need no Spring.NET package for this, and can use any test framework or mocking library.

## What this doesn't test

- **Aspects.** `new` returns your object, not a proxy: no transaction is opened, and nothing is retried or cached. Test an interceptor with a [proxy that you create by hand](../aspects/proxy-factory.md).
- **What the container does after the constructor**, such as setting properties or calling [start methods](../container/startup-and-shutdown.md). Do it in the test.
- **The configuration.** One [test with the container](index.md) finds a missing object or a misspelt name, except in objects that are created only on demand.
