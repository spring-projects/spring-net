---
title: Find objects by scanning
description: Let the container find classes with [Component] in your assemblies, and know which assemblies it skips.
---

Put `[Component]` on a class, and the container creates an object of it when it scans the assembly:

<!-- snippet: scanning-classes title="OrderService.cs" {1,7,12} -->
```csharp title="OrderService.cs" {1,7,12}
[Component]
public class PriceList
{
    public decimal PriceOf(string product) => product.Length;
}

[Service("orders")]
public class OrderService
{
    private readonly PriceList _prices;

    [Autowired]
    public OrderService(PriceList prices) => _prices = prices;

    public decimal Total(params string[] products) => products.Sum(_prices.PriceOf);
}
```
<!-- endsnippet -->

The second object is called `orders`. The first gets the full name of its type, `Shop.Scanning.PriceList`.

`[Component]` and `[Service]` are in the namespace `Spring.Stereotype`. The constructor needs [`[Autowired]`](autowiring.md), even if it is the only one.

::::tabs[Scan an assembly]

:::tab[Code]

<!-- snippet: scanning-program title="Program.cs" {3-5} -->
```csharp title="Program.cs" {3-5}
using var context = new CodeConfigApplicationContext();

var scanner = new AssemblyObjectDefinitionScanner("Shop"); // Shop.dll
scanner.WithIncludeFilter(type => type.Namespace == "Shop.Scanning");
context.Scan(scanner);

context.Refresh();
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: scanning-xml title="objects.xml" {4-6} -->
```xml title="objects.xml" {4-6}
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context">

  <context:component-scan base-assemblies="Shop">
    <context:include-filter type="regex" expression="^Shop\.Scanning\." />
  </context:component-scan>

</objects>
```
<!-- endsnippet -->

This also turns on `[Autowired]` and the [other attributes](xml-configuration.md#turn-on-attributes) for all objects of the container.

:::

::::

In code, always name the assembly. Without a name, as with `ScanWithTypeFilter`, the container first loads every `.dll` and `.exe` in the folder of the program and below it, except [those it skips](#assemblies-it-skips), and then looks at the filter. XML always does this: `base-assemblies` only chooses among the loaded ones.

## What it finds

- Classes with `[Component]`, `[Service]`, `[Repository]`, `[Controller]` or [`[Configuration]`](code-configuration.md), and classes that inherit from one.
- `[Repository]` also marks a class for the [translation of database exceptions](../../3.x/ado-net/exception-translation.md). The others differ only in name.
- [`[Scope]` and `[Lazy]`](lifetimes.md) work on these classes. `[DependsOn]` does nothing there.
- Abstract classes and interfaces are left out.

Two mistakes show no error: when nothing is found, and when two classes have the same name, where one is lost. [The log](logging.md) at level `Debug` lists what was registered.

## Assemblies it skips

Assemblies are skipped, without an error, when their name starts with one of these:

`Antlr3.Runtime`, `Apache.NMS`, `Common.Logging`, `FakeItEasy`, `log4net`, `Microsoft.`, `Mono.Cecil`, `mscorlib`, `NHibernate.`, `NUnit`, `NVelocity`, `Quartz`, `Spring.`, `System.`

So `Quartz.Jobs.dll` or `Spring.Shop.dll` of your own is never scanned. [Name the types](#name-the-types) instead.

## Filters in XML

`base-assemblies` is a list of beginnings of names, separated by commas without spaces. Inside, `<context:include-filter>` and `<context:exclude-filter>` choose the classes:

| `type` | `expression` |
|---|---|
| `regex` | A pattern for the full name of the class |
| `attribute` | The type of an attribute on the class |
| `assignable` | An interface, or the direct base class |
| `custom` | Your class that implements [ITypeFilter](api:Spring.Context.Attributes.TypeFilters.ITypeFilter) |

One matching include filter is enough, and an exclude filter always wins.

A misspelt type in a filter shows no error. An include filter then finds nothing, and an exclude filter excludes nothing. A misspelt `custom` filter is ignored: if it is the only one, every class is taken.

## Name the types

When you know the classes, register them without a scan:

<!-- snippet: scanning-types title="Program.cs" -->
```csharp title="Program.cs"
context.Register(typeof(PriceList), typeof(OrderService));
```
<!-- endsnippet -->

They get the same names, and their attributes work in the same way. A class that a scan would leave out, such as one without `[Component]`, throws an `ArgumentException`.

No file is searched, so this works where scanning finds nothing and shows no error:

- in a program that is published as a single file, because it has no assembly files. There, a scan doesn't find `[Configuration]` classes either.
- for classes in [skipped assemblies](#assemblies-it-skips).
