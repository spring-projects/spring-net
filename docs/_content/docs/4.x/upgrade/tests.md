---
title: Upgrade the test projects
description: Move tests that use the Spring.NET base classes to NUnit 5 or MSTest 4.
---

The base classes for tests kept their names and members. The test frameworks under them moved up.

| Package | Needs | Runs on |
|---|---|---|
| `Spring.Testing.NUnit` | NUnit 5.0.0 or later; it was 3.14 | .NET 10, .NET Framework 4.7.2 |
| `Spring.Testing.Microsoft` | MSTest 4.5.3 or later; it was 3.4.3 | .NET 8 to 10, .NET Framework 4.7.2 |

## NUnit

1. Update `Spring.Testing.NUnit`, `NUnit` and `NUnit3TestAdapter` together.
2. Move a test project on .NET 8 or 9 to .NET 10. `Spring.Testing.NUnit` has no build for them: NuGet takes the one for .NET Framework and warns with `NU1701`. Simple tests may run, but this is not supported.
3. Correct the classic asserts. `Assert.AreEqual` and its relatives compile only with C# 14. With an older C# version, use `ClassicAssert.AreEqual` from `NUnit.Framework.Legacy`, or `Assert.That`:

```csharp del={1} ins={2}
Assert.AreEqual(1, accounts.Count());
Assert.That(accounts.Count(), Is.EqualTo(1));
```

4. Turn messages with placeholders into interpolated strings: `"row {0}", i` becomes `$"row {i}"`. The old form gives `CS1503`.

The Spring.NET part of the test classes needs no change. For the rest, see the [breaking changes of NUnit](https://docs.nunit.org/articles/nunit/release-notes/breaking-changes.html).

## MSTest

Update `Spring.Testing.Microsoft`, `MSTest.TestFramework` and `MSTest.TestAdapter` together. The base classes need no change. MSTest has its own [migration guide](https://learn.microsoft.com/dotnet/core/testing/unit-testing-mstest-migration-v3-v4) from version 3 to 4.

## What to test first

Write one test that creates the whole container with the real configuration. It finds missing types, wrong property names and removed packages in seconds:

```csharp
[Test]
public void ContainerStarts()
{
    using var context = new XmlApplicationContext("file://~/objects.xml");
}
```

It doesn't look at objects with `singleton="false"` or `lazy-init="true"`: get each of those once with `GetObject`.

More about these classes: [Test with the container](../testing/index.md).
