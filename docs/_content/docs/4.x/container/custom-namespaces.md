---
title: Write an XML namespace of your own
description: Replace long object definitions with short elements such as <s:product>, with a schema and a parser.
---

Write a class that turns each of your elements into an object definition, and a schema that describes them. This pays off when many files repeat the same definitions, or when other teams use your library.

The goal is `<s:product>` in the place of an `<object>` with its properties:

<!-- snippet: custom-namespaces-xml title="objects.xml" {2,4} -->
```xml title="objects.xml" {2,4}
<objects xmlns="http://www.springframework.net"
         xmlns:s="http://shop.example/schema">

  <s:product id="book" price="12.50" />

  <object id="offer" type="Shop.CustomNamespaces.Offer, Shop">
    <property name="Product">
      <s:product price="7.00" />
    </property>
  </object>

</objects>
```
<!-- endsnippet -->

## The parser

<!-- snippet: custom-namespaces-parser title="ShopNamespaceParser.cs" {3,7,8,17} -->
```csharp title="ShopNamespaceParser.cs" {3,7,8,17}
public class ProductParser : AbstractSingleObjectDefinitionParser
{
    protected override Type GetObjectType(XmlElement element) => typeof(Product);

    protected override void DoParse(XmlElement element, ObjectDefinitionBuilder builder)
    {
        builder.AddPropertyValue("Name", element.GetAttribute("id"));
        builder.AddPropertyValue("Price", element.GetAttribute("price"));
    }
}

[NamespaceParser(
    Namespace = "http://shop.example/schema",
    SchemaLocation = "file://~/Reference/custom-namespaces-schema.xml")]
public class ShopNamespaceParser : NamespaceParserSupport
{
    public override void Init() => RegisterObjectDefinitionParser("product", new ProductParser());
}
```
<!-- endsnippet -->

- [`ObjectDefinitionBuilder`](api:Spring.Objects.Factory.Support.ObjectDefinitionBuilder) has methods for most of what `<object>` can do, such as `AddPropertyReference`, `AddConstructorArg` and `SetInitMethodName`. For the rest, use its `RawObjectDefinition`.
- The container converts the texts later, as it does for `<property>`.
- The `id` becomes the name of the object. An element without one is an error at the top level, and fine inside a `<property>`. To allow it everywhere, override `ShouldGenerateIdAsFallback`.
- For an element that creates several definitions, derive from [`AbstractObjectDefinitionParser`](api:Spring.Objects.Factory.Xml.AbstractObjectDefinitionParser) or implement [`IObjectDefinitionParser`](api:Spring.Objects.Factory.Xml.IObjectDefinitionParser), and register them in `parserContext.Registry`.

## The schema

<!-- snippet: custom-namespaces-schema title="custom-namespaces-schema.xml" -->
```xml title="custom-namespaces-schema.xml"
<xsd:schema xmlns:xsd="http://www.w3.org/2001/XMLSchema"
            targetNamespace="http://shop.example/schema">

  <xsd:element name="product">
    <xsd:complexType>
      <xsd:attribute name="id" type="xsd:ID" />
      <xsd:attribute name="price" type="xsd:decimal" use="required" />
    </xsd:complexType>
  </xsd:element>

</xsd:schema>
```
<!-- endsnippet -->

The container checks each file against it, so a missing `price` stops the start with the line number. Its address is `SchemaLocation`. A file must be copied to the output folder, or the registration fails with `Could not load schema from resource`. In a library, embed the file into the assembly:

```csharp
SchemaLocationAssemblyHint = typeof(ShopNamespaceParser), SchemaLocation = "/Shop.Schemas/shop.xsd"
```

That is the namespace and the name of the embedded resource, after a `/`.

:::danger[Never leave out the schema]
Without a `SchemaLocation`, the program hangs as soon as it reads a file with one of your elements. There is no error message.
:::

## Register it

Once, before the first file that uses it:

<!-- snippet: custom-namespaces-register title="Program.cs" {1} -->
```csharp title="Program.cs" {1}
NamespaceParserRegistry.RegisterParser(typeof(ShopNamespaceParser));

using var context = new XmlApplicationContext("file://~/Reference/custom-namespaces.xml");
var book = context.GetObject<Product>("book");
```
<!-- endsnippet -->

The registration holds for the whole process. In `app.config`, [`parsers`](../reference/xml-app-config.md) does the same.
