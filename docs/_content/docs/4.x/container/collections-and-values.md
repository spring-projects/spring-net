---
title: Set collections, values and nested objects
description: Write lists, dictionaries, dates, null and nested objects in XML.
---

In XML, use `<list>` and `<dictionary>` for collections, `value` for everything that can be written as text, and an `<object>` without a name for one that belongs to its owner alone. In [code](code-configuration.md), you write C# instead.

<!-- snippet: collections-and-values-class title="Shipping.cs" -->
```csharp title="Shipping.cs"
public class Shipping
{
    public IReadOnlyList<string> Carriers { get; set; }
    public IDictionary<string, decimal> Prices { get; set; }
    public IList<ICheck> Checks { get; set; }
    public TimeSpan Timeout { get; set; }
}
```
<!-- endsnippet -->

<!-- snippet: collections-and-values-xml title="objects.xml" {5,11,18-19,22} -->
```xml title="objects.xml" {5,11,18-19,22}
<object id="weightCheck" type="Shop.Values.WeightCheck, Shop" />

<object id="shipping" type="Shop.Values.Shipping, Shop">
  <property name="Carriers">
    <list>
      <value>Post</value>
      <value>Courier</value>
    </list>
  </property>
  <property name="Prices">
    <dictionary>
      <entry key="FI" value="4.90" />
      <entry key="SE" value="7.50" />
    </dictionary>
  </property>
  <property name="Checks">
    <list>
      <ref object="weightCheck" />
      <object type="Shop.Values.AddressCheck, Shop" />
    </list>
  </property>
  <property name="Timeout" value="30s" />
</object>
```
<!-- endsnippet -->

## Collections

| Element | For a property of type |
|---|---|
| `<list>` | `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>` |
| `<dictionary>` | `Dictionary<K,V>`, `IDictionary<K,V>` |
| `<dictionary key-type="string" value-type="int">` | `IReadOnlyDictionary<K,V>` |
| `<name-values>` with `<add key="" value=""/>` | `NameValueCollection` |
| `value="a,b"` | An array of simple values. Don't write spaces |

A list may mix `<value>`, `<ref>`, `<object>`, `<null/>` and other collections.

**A property without `set`:** give the type of the items, as in `<list element-type="int">`. The container adds them to the collection that is there.

**`HashSet<T>`:** `<set>` creates a collection type of Spring.NET, and the start fails. Call the constructor of `HashSet<T>`:

<!-- snippet: collections-and-values-set title="objects.xml" -->
```xml title="objects.xml"
<property name="Countries">
  <object type="System.Collections.Generic.HashSet&lt;string>, System.Core">
    <constructor-arg name="collection">
      <list element-type="string">
        <value>FI</value>
        <value>SE</value>
      </list>
    </constructor-arg>
  </object>
</property>
```
<!-- endsnippet -->

To add to the list of another definition, see [Share configuration](definition-inheritance.md).

## Values

| Type | Write |
|---|---|
| Number | `4.90`, with a point |
| `bool` | `true` or `false` |
| `enum` | `express`. Upper and lower case don't matter |
| `DateTime` | `2026-12-25` |
| `TimeSpan` | `10ms`, `30s`, `5m`, `1h` or `2d` |
| `Type` | `Shop.Order, Shop` |
| `Uri` | `https://example.com` |
| `null` | `<null/>` inside the property. `value=""` is an empty string |
| A calculated value | `expression="6 * 7"` instead of `value`: an [expression](expressions.md) |

In these forms, numbers and dates mean the same everywhere. Others, such as `02/03/2026`, depend on [the culture](type-conversion.md).

:::caution[A `TimeSpan` without a unit means days]
`value="30"` is 30 days.
:::

[Convert values](type-conversion.md) lists all types and shows how to add your own. [Read settings](settings.md) takes values from a file or from the environment.

## Nested objects

`AddressCheck` above has no name. No other object can use it, and `GetObject` doesn't find it. The container disposes it if its owner is a singleton.
