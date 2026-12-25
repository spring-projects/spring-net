---
title: Test with the container
description: Let NUnit or MSTest start the container once, set the properties of your test class, and replace some of the objects.
---

A base class for NUnit or MSTest starts the container and sets the properties of your test class before each test. Use it to test your configuration, and objects that need the container because of their [aspects](../aspects/index.md) or [transactions](transactions.md). For all others, [call the constructor yourself](unit-tests.md).

| Test framework | Package | Runs on |
|---|---|---|
| NUnit 5 | `Spring.Testing.NUnit` | .NET 10, .NET Framework 4.7.2 |
| MSTest 4 | `Spring.Testing.Microsoft` | .NET 8 to 10, .NET Framework 4.7.2 |

Set the test framework to at least the version that the package needs: `NUnit` 5.0.0, or `MSTest` 4.5.3 (with separate packages, both `MSTest.TestFramework` and `MSTest.TestAdapter`). The templates of `dotnet new` can bring an older one. NUnit then fails with `NU1605`. MSTest finds no tests and reports no error.

## Write the test

This tests the application of the [quick start](../start/quick-start.md). When the test project refers to the project `Shop`, the build copies `objects.xml` along.

::::tabs[Framework]

:::tab[NUnit]

<!-- snippet: testing-nunit title="OrderServiceTests.cs" -->
```csharp title="OrderServiceTests.cs"
[TestFixture]
public class OrderServiceTests : AbstractDependencyInjectionSpringContextTests
{
    protected override string[] ConfigLocations => ["file://~/objects.xml"];

    // Set before each test, with the object of this type.
    public OrderService Orders { get; set; }

    [Test]
    public void ReportsOpenOrders()
    {
        Assert.That(Orders.Report(), Is.EqualTo("Open orders: books, coffee"));
    }
}
```
<!-- endsnippet -->

It needs `using NUnit.Framework;` and `using Spring.Testing.NUnit;`.

:::

:::tab[MSTest]

```csharp title="OrderServiceTests.cs"
[TestClass]
public class OrderServiceTests : AbstractDependencyInjectionSpringContextTests
{
    protected override string[] ConfigLocations => ["file://~/objects.xml"];

    // Set before each test, with the object of this type.
    public OrderService Orders { get; set; }

    [TestMethod]
    public void ReportsOpenOrders()
    {
        Assert.AreEqual("Open orders: books, coffee", Orders.Report());
    }
}
```

It needs `using Spring.Testing.Microsoft;`.

:::

::::

## Test that the container starts

Write this test first, with the real configuration. It finds missing types, wrong names of properties and removed packages in seconds:

<!-- snippet: testing-container-starts title="ContainerTests.cs" -->
```csharp title="ContainerTests.cs"
[Test]
public void ContainerStarts()
{
    using var context = new XmlApplicationContext("file://~/objects.xml");
}
```
<!-- endsnippet -->

It doesn't look at objects with `singleton="false"` or `lazy-init="true"`. Get each of those once with `GetObject`.

## Use a configuration class

`ConfigLocations` is for XML files. For a `[Configuration]` class, start the container yourself, in a base class for all your tests:

<!-- snippet: testing-configuration-class title="ShopTests.cs" -->
```csharp title="ShopTests.cs"
public abstract class ShopTests : AbstractDependencyInjectionSpringContextTests
{
    // Only a name here: tests with the same name share one container.
    protected override string[] ConfigLocations => ["ShopConfiguration"];

    protected override IConfigurableApplicationContext LoadContextLocations(string[] locations)
    {
        var context = new CodeConfigApplicationContext();
        context.Register<ShopConfiguration>();
        context.Refresh();
        return context;
    }
}
```
<!-- endsnippet -->

## Replace an object

**With a configuration class**, derive a class for the tests, and override the method. Register the derived class in the place of the other:

<!-- snippet: testing-replace-code title="TestConfiguration.cs" -->
```csharp title="TestConfiguration.cs"
[Configuration]
public class TestConfiguration : ShopConfiguration
{
    public override IOrderRepository OrderRepository() => new NoOrders();
}
```
<!-- endsnippet -->

**With XML**, give the test its own version of the object in a second file:

<!-- snippet: testing-replace -->
```csharp
// Both files define orderRepository, and the later one wins.
protected override string[] ConfigLocations => ["file://~/objects.xml", "file://~/Testing/no-orders.xml"];
```
<!-- endsnippet -->

```xml title="Testing/no-orders.xml"
<objects xmlns="http://www.springframework.net">
  <object id="orderRepository" type="Shop.Tests.NoOrders, Shop.Tests" />
</objects>
```

In both, `NoOrders` is a class of the test project that implements `IOrderRepository`. The build has to copy the file:

```xml title="Shop.Tests.csproj"
<ItemGroup>
  <None Update="Testing/no-orders.xml" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

## What is injected

- Each public property with a setter, even a private one, gets the object of its type. If there is none, or more than one, the test fails with an `UnsatisfiedDependencyException`.
- Properties of simple types, such as `string`, `int` and `bool`, are left alone.
- Get an object by its name with `applicationContext.GetObject<IOrderRepository>("orderRepository")`.
- For properties that the container can't fill, set `DependencyCheck = false` in the constructor of the test class.
- In MSTest, a property `TestContext` is such a case. Take the `TestContext` as a constructor parameter instead.

## One container for many tests

Test classes with the same `ConfigLocations` share one container, and its singletons with it. This saves time, but a test sees what an earlier one changed:

- **Call `SetDirty()`** in a test that changes a singleton. The next test gets a new container.
- **Don't run these classes in parallel.** The store of the containers has no lock. NUnit runs tests one after the other unless you ask for more. A new MSTest project does ask: `dotnet new mstest` writes `[assembly: Parallelize(...)]`. Replace that line with `[assembly: DoNotParallelize]`.
- **Dispose the containers at the end.** Nothing does it for you:

<!-- snippet: testing-cleanup title="ContainerCleanup.cs" -->
```csharp title="ContainerCleanup.cs"
[SetUpFixture]
public class ContainerCleanup
{
    [OneTimeTearDown]
    public void DisposeContainers() => AbstractSpringContextTests.ClearContextCache();
}
```
<!-- endsnippet -->

Put this class into the top namespace of your tests. In MSTest, make the call in a `public static void` method with `[AssemblyCleanup]`, in a class with `[TestClass]`. Without `[TestClass]`, it is not called.
