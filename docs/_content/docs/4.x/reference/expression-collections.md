---
title: "Expression language: collections, lambdas and functions"
description: Filter, transform, sort and sum a collection inside an expression, and call functions of your own.
---

`?{…}` picks elements of a collection, `!{…}` takes a value from each, and functions such as `sum()` work on the result. The samples use the order of [Expression language](expression-language.md), with the lines `book` (2 at 12.5) and `coffee` (1 at 7).

## Pick and transform

Inside the braces, names belong to the element. `#this` is the element itself, and `#root` the order.

| Expression | Result | |
|---|---|---|
| `Lines.!{Product}` | `{"book", "coffee"}` | One value of each element |
| `Lines.!{Price * Count}` | `{25.0m, 7m}` | |
| `Tags.!{#this + '!'}` | `{"gift!", "fast!"}` | |
| `Lines.?{Count > 1}.!{Product}` | `{"book"}` | The elements that match |
| `Lines.?{Price > #root.Lines[1].Price}.!{Product}` | `{"book"}` | |
| `Lines.?{Count > 0, 1, 1}.!{Product}` | `{"coffee"}` | From the second match to the second |
| `Lines.^{Count > 0}.Product` | `"book"` | The first match |
| `Lines.${Count > 0}.Product` | `"coffee"` | The last match |
| `Lines.^{Count > 9}` | `null` | No match |
| `Addresses.!{Key}` | `{"home"}` | A dictionary has elements with `Key` and `Value` |
| `Coupon.!{Length}` | `ArgumentException` | `null` is no collection |

`!{…}`, `?{…}` and `^{…}` work on everything that `foreach` can read. `${…}` needs a list or an array: for a `HashSet`, write `.!{#this}` before it. The result of `!{…}` and `?{…}` is an `ArrayList`.

## Create

| Expression | Result | |
|---|---|---|
| `{1, 'a', null}` | `{1, "a", null}` | An `ArrayList` |
| `#{'a' : 1}` | `{"a": 1}` | A `Hashtable` |
| `#{'a' : 1}['a']` | `1` | |
| `Lines.!{(#{'p' : #this.Product})['p']}` | `{"book", "coffee"}` | Inside `#{…}`, a name without `#this` belongs to the order |
| `new string[] {'a', 'b'}` | `{"a", "b"}` | An array |

`{}` and `#{}` are syntax errors. Write `new System.Collections.ArrayList()` for an empty list.

## Functions

They need an array, a list or a dictionary. For a `HashSet` or the result of a LINQ method, write `.!{#this}` before the function. The case of the names matters.

| Expression | Result | |
|---|---|---|
| `Lines.count()` | `2` | |
| `Coupon.count()` | `0` | For `null`. `sum`, `average`, `min` and `max` throw a `NullReferenceException`, the others give `null` |
| `Seen.count()` | `ArgumentException` | A `HashSet` |
| `Seen.!{#this}.count()` | `1` | |
| `Lines.!{Price * Count}.sum()` | `32.0m` | |
| `{4, 1, 3}.sum()` | `8.0` | A `double`, unless there is a `decimal` |
| `{1, 2, null}.average()` | `1.5` | `null` doesn't count |
| `Lines.?{Count > 9}.!{Price}.sum()` | `0.0` | A `double` |
| `Lines.?{Count > 9}.!{Price}.average()` | `NaN` | |
| `{4, 1, 3}.max()` | `4` | `null` if it is empty |
| `{4, 1, 3}.min()` | `1` | Unreliable with a `null` in it: use `nonNull()` first |
| `{4, 1, 3}.sort()` | `{1, 3, 4}` | |
| `{4, 1, 3}.sort(false)` | `{4, 3, 1}` | Descending |
| `{4, 1.5}.sort()` | `InvalidOperationException` | All elements must have the same type |
| `Lines.orderBy('Price').!{Product}` | `{"coffee", "book"}` | An expression, as text |
| `{1, 2, 3}.reverse()` | `{3, 2, 1}` | |
| `{1, 2, 1, null}.distinct()` | `{1, 2}` | `distinct(true)` keeps `null` |
| `{1, null, 2}.nonNull()` | `{1, 2}` | |
| `{'1', '2'}.convert(int)` | `{1, 2}` | An array of this type |

## Combine {#combine}

| Expression | Result | |
|---|---|---|
| `{1, 2, 3} + {3, 4}` | `{1, 2, 3, 4}` | In one of them. No duplicates |
| `{1, 2, 3} - {3, 4}` | `{1, 2}` | Only in the first |
| `{1, 2, 3} * {3, 4}` | `{3}` | In both |
| `#{'a' : 1} + #{'a' : 2}` | `{"a": 1}` | The first wins |

The result is a set of Spring.NET, or a `Hashtable` for two dictionaries. `distinct()` gives such a set, too. With more than a few elements, a set has no fixed order, and `[0]` and `in` don't work on any. Write `.!{#this}` after it for a list, and sort it if the order matters.

## Lambdas

A lambda is a function inside an expression. It has its parameters between `{|` and `|`, and uses them with `$`. Give it a name, and call it with `#`:

<!-- snippet: expression-collections-lambda title="Program.cs" -->
```csharp title="Program.cs"
var variables = new Dictionary<string, object>();
Expression.RegisterFunction("total", "{|line| $line.Price * $line.Count}", variables);
var totals = ExpressionEvaluator.GetValue(order, "Lines.!{#total(#this)}", variables); // {25.0m, 7m}
```
<!-- endsnippet -->

- An expression can define one too: `(#max = {|x, y| $x > $y ? $x : $y}; #max(5, 25))` is 25. It needs a dictionary for the variables.
- A lambda can call itself.
- `orderBy` accepts one: `Lines.orderBy({|a, b| $b.Price.CompareTo($a.Price)})` sorts descending.
- Neither the text nor the lambda of `orderBy` can use your variables: `#rate` in it throws an `InvalidOperationException`.

## Functions in C#

A delegate among the variables is called the same way:

<!-- snippet: expression-collections-delegate title="Program.cs" -->
```csharp title="Program.cs"
variables["round"] = (Func<decimal, decimal>) Math.Ceiling;
var rounded = ExpressionEvaluator.GetValue(order, "#round(Lines[0].Price)", variables); // 13m
```
<!-- endsnippet -->

To call it like a method, as in `Price.Gross(0.25m)`, use [`RegisterExtensionMethod`](../container/expressions.md#what-you-can-write). For a function of a collection, write a processor:

<!-- snippet: expression-collections-processor title="MedianProcessor.cs" -->
```csharp title="MedianProcessor.cs"
public class MedianProcessor : ICollectionProcessor
{
    public object Process(ICollection source, object[] args)
    {
        var sorted = source.Cast<decimal>().OrderBy(value => value).ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
```
<!-- endsnippet -->

<!-- snippet: expression-collections-processor-use title="Program.cs" -->
```csharp title="Program.cs"
var variables = new Dictionary<string, object> { ["median"] = new MedianProcessor() };
var median = ExpressionEvaluator.GetValue(order, "Lines.!{Price}.median()", variables); // 9.75m
```
<!-- endsnippet -->

Functions, delegates and processors are all in the dictionary of variables. Fill it once. Several threads can read it, but an expression that assigns a variable needs a copy of its own.
