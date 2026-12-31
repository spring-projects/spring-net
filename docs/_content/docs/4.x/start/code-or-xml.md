---
title: Code, attributes or XML
description: Three ways to describe objects, which one to choose, and how to mix them.
---

You can describe the same object in three ways. The container does not care which, and one application can use all of them.

## Choose

| | Configuration classes | Attributes on your classes | XML |
|---|---|---|---|
| Looks like | `[ObjectDef]` methods | `[Component]`, `[Autowired]` | `<object id="…">` |
| Good for | New code | Many classes of the same kind | Existing applications; changes without a build |
| The compiler finds mistakes | Yes | Partly | No, the container does when it starts |
| Rename in the editor works | Yes | Yes | No |
| Your classes know Spring.NET | No | Yes | No |
| Can describe classes you don't own | Yes | No | Yes |

**For new code, use configuration classes.** One place shows which objects exist, and your classes stay free of Spring.NET.

**Keep the XML you have.** It is fully supported, and there is no need to convert it. Write new objects in code beside it.

## Mix them

### Use XML objects from code

A configuration class can import an XML file, and get its objects through a property:

<<< @/test/Spring/Spring.Documentation.Tests/Start/MixingTests.cs#mixing-code{2}[NewConfiguration.cs]

The property is there because an `[ObjectDef]` method cannot have parameters. `[Configuration]` is in the namespace `Spring.Context.Attributes`, and `[Autowired]` in `Spring.Objects.Factory.Attributes`.

### Use code from XML

An application that starts from XML can look for configuration classes in its assemblies:

<<< @/test/Spring/Spring.Documentation.Tests/Start/scanning.xml#mixing-xml{4-6}[objects.xml]

This takes the classes with `[Configuration]` or `[Component]` from one namespace. Without the filter, it takes them from every assembly whose name starts with `Shop`.

:::caution[`[Autowired]` needs a line of XML]
Without `<context:component-scan>` or `<context:attribute-config/>` in the file, `[Autowired]` does nothing: the property stays `null`, and there is no error.
:::

:::caution[Names that are never scanned]
Scanning skips assemblies whose names start with `Spring.`, `Quartz`, `NHibernate.` and some others. An application called `Spring.Shop` finds nothing.
:::

## What is shorter in XML

`<tx:attribute-driven/>` and `<aop:config>` have no attribute that replaces them. Import a small XML file with `[ImportResource("file://~/objects.xml")]`, or define the objects behind them in code: [transactions](../data/transactions.md#without-xml), [aspects](../aspects/index.md#switch-it-on).

More about each way: [configuration in code](../container/code-configuration.md), whose classes have [a few rules](../container/code-configuration.md#rules), [scanning](../container/scanning.md) and [configuration in XML](../container/xml-configuration.md). All [attributes](../reference/attributes.md) and [XML elements](../reference/xml-objects.md) are in the reference.
