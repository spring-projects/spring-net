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

<!-- snippet: mixing-code title="NewConfiguration.cs" {2} -->
```csharp title="NewConfiguration.cs" {2}
[Configuration]
[ImportResource("file://~/Start/repositories.xml")]
public class NewConfiguration
{
    // An object that the XML file describes.
    [Autowired]
    public IOrderRepository Repository { get; set; }

    [ObjectDef]
    public virtual OrderService OrderService() => new OrderService(Repository);
}
```
<!-- endsnippet -->

The property is there because an `[ObjectDef]` method cannot have parameters. `[Configuration]` is in the namespace `Spring.Context.Attributes`, and `[Autowired]` in `Spring.Objects.Factory.Attributes`.

### Use code from XML

An application that starts from XML can look for configuration classes in its assemblies:

<!-- snippet: mixing-xml title="objects.xml" {4-6} -->
```xml title="objects.xml" {4-6}
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context">

  <context:component-scan base-assemblies="Shop">
    <context:include-filter type="regex" expression="^Shop\.Repositories\." />
  </context:component-scan>

  <object id="orderService" type="Shop.OrderService, Shop" autowire="constructor" />

</objects>
```
<!-- endsnippet -->

This takes the classes with `[Configuration]` or `[Component]` from one namespace. Without the filter, it takes them from every assembly whose name starts with `Shop`.

:::caution[`[Autowired]` needs a line of XML]
Without `<context:component-scan>` or `<context:attribute-config/>` in the file, `[Autowired]` does nothing: the property stays `null`, and there is no error.
:::

:::caution[Names that are never scanned]
Scanning skips assemblies whose names start with `Spring.`, `Quartz`, `NHibernate.` and some others. An application called `Spring.Shop` finds nothing.
:::

## Rules for configuration classes

- The class is not `sealed`, and the methods are `public virtual` without parameters.
- To use another object of the same class, call its method. To use one from elsewhere, take it through an `[Autowired]` property.
- `[Import(typeof(OtherConfiguration))]` adds another class, and `[ImportResource("file://~/objects.xml")]` an XML file beside the program.

## What only XML can do

The short elements, such as `<tx:attribute-driven/>` or `<aop:config>`, have no attribute that replaces them. Put them into a small XML file, and import it with `[ImportResource]`.

More about each way: [configuration in code](../container/code-configuration.md), [scanning](../container/scanning.md) and [configuration in XML](../container/xml-configuration.md). All [attributes](../../3.x/codeconfig-attributes.md) and [XML elements](../../3.x/spring-objects-xsd.md) are in the reference.
