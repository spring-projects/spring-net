---
title: Move an XML configuration to code
description: Replace an XML file with a configuration class, one object at a time, while the program keeps running.
---

Let a configuration class import the XML file, then move one object after another into the class. The program runs after every step.

You don't have to do this: [XML is fully supported](../start/code-or-xml.md). It pays off where the configuration changes often, because the compiler then finds the mistakes.

## Run the example

The example prints prime numbers. It has the same three objects in XML and in C#:

```sh
cd examples/Spring/Spring.CodeConfig.Migration/src/SpringApp
dotnet run
```

```text
2,3,5,7,11
13,17,19,23,29
31,37,41,43,47
```

## Before

A report needs a formatter and a generator, and the generator needs an engine:

<!-- snippet: xml-to-code-before title="application-context.xml" -->
```xml title="application-context.xml"
<object name="ConsoleReport" type="Primes.ConsoleReport, Primes">
  <constructor-arg ref="PrimeGenerator"/>
  <constructor-arg ref="OutputFormatter"/>
  <property name="MaxNumber" value="1000"/>
</object>

<object name="PrimeGenerator" type="Primes.PrimeGenerator, Primes">
  <constructor-arg>
    <object type="Primes.PrimeEvaluationEngine, Primes"/>
  </constructor-arg>
</object>

<object name="OutputFormatter" type="Primes.OutputFormatter, Primes"/>
```
<!-- endsnippet -->

<!-- snippet: xml-to-code-start-xml title="Program.cs" -->
```csharp title="Program.cs"
private static IApplicationContext CreateContainerUsingXML()
{
    return new XmlApplicationContext("application-context.xml");
}
```
<!-- endsnippet -->

## After

<!-- snippet: xml-to-code-after title="PrimesConfiguration.cs" -->
```csharp title="PrimesConfiguration.cs"
[Configuration]
public class PrimesConfiguration
{
    [ObjectDef]
    public virtual ConsoleReport ConsoleReport()
    {
        ConsoleReport report = new ConsoleReport(OutputFormatter(), PrimeGenerator());

        report.MaxNumber = Convert.ToInt32(ConfigurationManager.AppSettings.Get("MaximumNumber"));
        return report;
    }

    [ObjectDef]
    public virtual IOutputFormatter OutputFormatter()
    {
        return new OutputFormatter();
    }

    [ObjectDef]
    public virtual IPrimeGenerator PrimeGenerator()
    {
        return new PrimeGenerator(new PrimeEvaluationEngine());
    }
}
```
<!-- endsnippet -->

<!-- snippet: xml-to-code-start-code title="Program.cs" -->
```csharp title="Program.cs"
private static IApplicationContext CreateContainerUsingCodeConfig()
{
    CodeConfigApplicationContext ctx = new CodeConfigApplicationContext();
    ctx.ScanAllAssemblies();
    ctx.Refresh();
    return ctx;
}
```
<!-- endsnippet -->

`ScanAllAssemblies` looks for configuration classes in all assemblies. In your own program, [name the class](../container/index.md): nothing else is found by accident.

`Main` calls one of the two methods. Move the comment to try the other: the output is the same.

## Move in small steps

**1. Import the file.** Write a class that has no method yet, and start the container with it, as in "After":

```csharp title="PrimesConfiguration.cs"
[Configuration]
[ImportResource("file://~/application-context.xml")]
public class PrimesConfiguration
{
}
```

All objects still come from the XML. Run the program, and commit.

**2. Move an object that needs no other one.** Here this is `OutputFormatter`. Add its method to the class, and delete its element from the XML:

```csharp
[ObjectDef]
public virtual IOutputFormatter OutputFormatter() => new OutputFormatter();
```

The report in the XML still finds it, because `ref="OutputFormatter"` is the name of the method. Run the program again.

**3. Go on with the objects that need only moved ones**, here `PrimeGenerator`, then `ConsoleReport`. If you have to move an object earlier than something it needs, take that [through an `[Autowired]` property](../start/code-or-xml.md#mix-them).

**4. Delete the file and `[ImportResource]`** when nothing is left. Elements such as `<tx:attribute-driven/>` have no attribute that replaces them: leave them in a small file, or [define the objects behind them](../data/transactions.md#without-xml).

:::caution[Delete the element in the same step]
If the XML has an object with the name of your method, the one from the XML is used, and your new method never runs. If the name is in `Names`, it is the other way round: the object from the XML is never created. Neither case gives an error.
:::

## Translate the parts

| XML | C# |
|---|---|
| `<object id="Report" type="…">` | A `public virtual` method `Report()` with `[ObjectDef]` |
| `id="my-report"`, or several names | `[ObjectDef(Names = "my-report")]`, several as `"a,b"` without a space. The name of the method stays valid too |
| `<constructor-arg ref="Formatter"/>` | Call the method: `new Report(Formatter())` |
| `<property name="MaxNumber" value="1000"/>` | `new Report { MaxNumber = 1000 }` |
| `<object>` inside a property or argument | `new`, without a method of its own |
| `${MaximumNumber}` | [Read the setting](../container/settings.md) |
| `singleton="false"` | `[Scope(ObjectScope.Prototype)]` |
| `lazy-init="true"`, `depends-on="Database"` | `[Lazy]`, `[DependsOn("Database")]` |
| `init-method="Open"` | `[ObjectDef(InitMethod = "Open")]` |
| `parent="base"` | A normal C# method that sets the common values |
| `<import resource="other.xml"/>` | `[ImportResource("file://~/other.xml")]`, or `[Import(typeof(…))]` for a class. Without `file://~/`, the folder of the program, the path starts at the current directory |

## What to watch

- **Names keep upper and lower case.** A method `Outputformatter` isn't found by `ref="OutputFormatter"`, and the start fails.
- **The order of arguments counts now.** The XML above passes the generator first, although the constructor wants the formatter first. The container sorts them by type; C# doesn't, and the compiler tells you.
- **The return type counts.** Others find the object by it, so return [the type they ask for](../container/code-configuration.md).
- **A start is a good test.** It creates all singletons, so [one test that starts the container](../testing/index.md) finds most mistakes. Ask it for prototypes and lazy objects by name.

[Configure in code](../container/code-configuration.md) has all rules for the class. The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.CodeConfig.Migration).
