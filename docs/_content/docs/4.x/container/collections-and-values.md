---
title: Set collections, values and nested objects
description: Write lists, dictionaries, dates, null and nested objects in XML.
---

In XML, use `<list>` and `<dictionary>` for collections, `value` for everything that can be written as text, and an `<object>` without a name for one that belongs to its owner alone. In [code](code-configuration.md), you write C# instead.

<<< @/test/Spring/Spring.Documentation.Tests/Container/CollectionsAndValuesTests.cs#collections-and-values-class[Shipping.cs]

<<< @/test/Spring/Spring.Documentation.Tests/Container/collections-and-values.xml#collections-and-values-xml{5,11,18-19,22}[objects.xml]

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

<<< @/test/Spring/Spring.Documentation.Tests/Container/collections-and-values-more.xml#collections-and-values-set[objects.xml]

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
