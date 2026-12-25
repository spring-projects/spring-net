---
title: Upgrade the test projects
description: Move tests that use the Spring.NET base classes to NUnit 5 or MSTest 4.
---

The base classes for tests kept their names and members. The test frameworks under them moved up.

| Package | Needs | Runs on |
|---|---|---|
| `Spring.Testing.NUnit` | NUnit 5.0.0 or later; it was 3.14 | .NET 10, .NET Framework 4.7.2 |
| `Spring.Testing.Microsoft` | MSTest 4.5.2 or later; it was 3.4.3 | .NET 8 to 10, .NET Framework 4.7.2 |

## NUnit

1. Update `Spring.Testing.NUnit`, `NUnit` and `NUnit3TestAdapter` together.
2. Move a test project on .NET 8 or 9 to .NET 10. NUnit 5 has no build for them that the package can use, and NuGet reports `NU1202`.
3. Correct the classic asserts. `Assert.AreEqual` and its relatives compile only with C# 14. With an older C# version, use `ClassicAssert.AreEqual` from `NUnit.Framework.Legacy`, or `Assert.That`:

```csharp del={1} ins={2}
Assert.AreEqual(1, accounts.Count());
Assert.That(accounts.Count(), Is.EqualTo(1));
```

This test ran on 3.x, and runs unchanged on 4.0:

<!-- snippet: transactional-test title="AccountsTests.cs" -->
```csharp title="AccountsTests.cs"
// Each test runs in a transaction that is rolled back.
[TestFixture]
public class AccountsTests : AbstractTransactionalDbProviderSpringContextTests
{
    // XML only: there is no way to name a [Configuration] class here.
    protected override string[] ConfigLocations => ["file://Data/transactions.xml"];

    // Set by type before each test.
    public IAccounts Accounts { get; set; }

    protected override void OnSetUpBeforeTransaction() =>
        AdoTemplate.ExecuteNonQuery(CommandType.Text, "create table if not exists account(name text); delete from account");

    [Test, Repeat(2)]
    public void AddsAnAccount()
    {
        Accounts.Add("in a test", fail: false);

        Assert.That(Accounts.Count(), Is.EqualTo(1));
    }

    [Test]
    public void EarlierTestsLeftNothing() => Assert.That(Accounts.Count(), Is.Zero);
}
```
<!-- endsnippet -->

## MSTest

Update `Spring.Testing.Microsoft`, `MSTest.TestFramework` and `MSTest.TestAdapter` together. The base classes need no change. MSTest has its own [migration guide](https://learn.microsoft.com/dotnet/core/testing/unit-testing-mstest-migration-v3-v4) from version 3 to 4.

## What to test first

Write one test that creates the whole container with the real configuration. It finds missing types, wrong property names and removed packages in seconds:

```csharp
[Test]
public void ContainerStarts()
{
    using var context = new XmlApplicationContext("file://objects.xml");
}
```

More about these classes is in the [3.x manual](../../3.x/testing.md).
