---
title: Configure in XML
description: Describe objects in an XML file - names, types, several files, defaults, and what the error messages mean.
---

Write an `<object>` for each object, with a name and a type, and give the file to `XmlApplicationContext`:

<!-- snippet: xml-configuration-file title="objects.xml" -->
```xml title="objects.xml"
<objects xmlns="http://www.springframework.net">

  <import resource="xml-configuration-payments.xml" />

  <object id="files" type="Shop.XmlConfiguration.OrderFiles, Shop">
    <constructor-arg name="folder" value="orders" />
  </object>

  <object id="orderService" name="orders,sales"
          type="Shop.XmlConfiguration.OrderService, Shop">
    <constructor-arg name="files" ref="files" />
    <property name="MaxLines" value="50" />
  </object>

</objects>
```
<!-- endsnippet -->

| Part | Meaning |
|---|---|
| `id` | The name of the object, unique in the file |
| `name` | More names, separated by commas |
| `type` | The class, a comma, and the assembly without `.dll` |
| `<constructor-arg>`, `<property>` | [What the object needs](injection.md): `ref` for another object, `value` for text |
| `<import>` | Another file. The path is relative to this file |

In an `<object>`, write `<constructor-arg>` before `<property>`. The other order is an error.

[Start a container](index.md) shows the program. The file must be [copied beside it](../start/quick-start.md#describe-and-start). [XML: objects](../reference/xml-objects.md) lists every element.

## Write a type

| Type | In XML |
|---|---|
| A class | `Shop.OrderService, Shop` |
| A class inside another | `Shop.Order+Line, Shop` |
| A generic class | `Shop.Store&lt;Shop.Order>, Shop` |
| A class of .NET | `System.Collections.Generic.List&lt;string>, mscorlib` |

- XML needs `&lt;` for `<`.
- Between `&lt;` and `>`, put a type and its assembly in square brackets: `System.Collections.Generic.List&lt;[Shop.Order, Shop]>, mscorlib`.
- Without an assembly, the container searches only those that are already loaded. That depends on what ran before, so write it.
- `mscorlib` works on both runtimes, `System.Private.CoreLib` only on modern .NET.

## Use several files

<!-- snippet: xml-configuration-files title="Program.cs" -->
```csharp title="Program.cs"
using var context = new XmlApplicationContext(
    "file://~/Container/xml-configuration.xml",
    "file://~/Container/xml-configuration-test.xml");
```
<!-- endsnippet -->

An object in a later file replaces the one with the same name. This is a way to exchange an object in a test.

| Path | Place |
|---|---|
| `file://~/objects.xml` | The folder of the program |
| `file://objects.xml` | The current folder, which depends on how the program is started |
| `assembly://Shop/Shop/objects.xml` | A file embedded in an assembly: assembly, namespace, file |

[Load files and other resources](resources.md) has the rest.

## Set defaults for a file

| Attribute of `<objects>` | Meaning for each object in the file |
|---|---|
| `default-lazy-init="true"` | [Created when needed](lifetimes.md) |
| `default-autowire="constructor"` | [Autowired by type](autowiring.md) |
| `default-init-method="Open"` | [Called at the start](startup-and-shutdown.md). Every object needs this method, or the start fails |
| `default-destroy-method="Close"` | Called at the end, where it exists |

To share values between some objects only, use a [parent definition](definition-inheritance.md).

## Turn on attributes

In XML, the container ignores `[Autowired]`, `[Qualifier]`, `[Value]`, `[Required]`, `[PostConstruct]` and `[PreDestroy]` in your classes, without an error. One element turns them on:

```xml title="objects.xml" {4}
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context">

  <context:attribute-config />

</objects>
```

## Get help from the editor

The container checks each file against the schemas inside its assemblies. For completion in the editor, tell it where they are:

```xml title="objects.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://www.springframework.net
           https://springframework.net/xsd/spring-objects.xsd">

</objects>
```

The container itself never downloads this address.

## When the start fails

| Message | Cause |
|---|---|
| `The 'typ' attribute is not declared` | A misspelt attribute. For elements it is similar |
| `Cannot resolve type [...]` | A misspelt type, or its assembly isn't there |
| `'MaxLine' node cannot be resolved` | The class has no such property |
| `IOException parsing XML document` | The file isn't there. Was it copied beside the program? |

Except for the last, the message has the file and the line. A lazy object with a wrong type fails only when something asks for it.
