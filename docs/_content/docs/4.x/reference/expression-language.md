---
title: Expression language
description: Every literal, operator and construct of an expression, with a sample and its result.
---

An expression is text that names members of an object and calculates with them. This page has each construct with its result. [Use expressions](../container/expressions.md) shows how to evaluate one, in C# and in XML, and [Collections, lambdas and functions](expression-collections.md) has the rest of the language.

All results are those of this order:

<!-- snippet: expression-language-order title="Program.cs" -->
```csharp title="Program.cs"
var order = new Order
{
    Customer = new Customer { Name = "Ada", City = "Oslo" },
    Status = OrderStatus.Paid,
    Placed = new DateTime(2026, 3, 1),
    Coupon = null,
    Tags = ["gift", "fast"],
    Addresses = new Dictionary<string, string> { ["home"] = "Main Street 1" },
    Lines =
    [
        new Line { Product = "book", Price = 12.5m, Count = 2 },
        new Line { Product = "coffee", Price = 7m, Count = 1 }
    ]
};
```
<!-- endsnippet -->

`12.5m` is a `decimal`, `8.0` a `double`. An exception in the column "Result" is what the expression throws.

## Values

| Expression | Result | |
|---|---|---|
| `42` | `42` | `int`, or `long` if it is too large |
| `5L` | `5L` | `long`. Also `5u` and `5UL` |
| `0xFF` | `255` | |
| `1.5` | `1.5` | `double`. Also `1e3`, and `1.5f` for `float` |
| `1.5m` | `1.5m` | `decimal`. Use it for money |
| `'text'` | `"text"` | Always in single quotes |
| `'it''s'` | `"it's"` | A quote is written twice. `\` has no meaning |
| `true` | `true` | `true`, `false` and `null` are in lower case |
| `date('2026-03-01')` | `2026-03-01` | |
| `date('01.03.2026', 'dd.MM.yyyy')` | `2026-03-01` | With a format |

`date` with one argument reads the text in the culture of the thread. `2026-03-01` means the same in all cultures with the Gregorian calendar, but another year in Thai or Persian. With a format, the culture doesn't matter.

## Members

| Expression | Result | |
|---|---|---|
| `Customer.Name` | `"Ada"` | |
| `customer.name` | `"Ada"` | Upper and lower case don't matter |
| `_version` | `7` | Fields, and members that aren't public, work too |
| `Lines[0].Product` | `"book"` | `[1, 0]` for an array of two dimensions |
| `Addresses['home']` | `"Main Street 1"` | |
| `Addresses['work']` | `null` | A missing key |
| `Lines[5]` | `InvalidPropertyException` | |
| `Coupon.Length` | `NullValueInNestedPathException` | There is no `?.` |
| `HasProduct('book')` | `true` | |
| `Customer.Name.ToUpper()` | `"ADA"` | |
| `Customer.Name.toupper()` | `ArgumentException` | If a method has overloads, case matters |

Arguments are converted from one number type to another, but not from text.

The words `and`, `between`, `false`, `in`, `is`, `like`, `matches`, `new`, `null`, `or`, `true` and `xor` belong to the language. A property with such a name needs a capital letter: `Like`.

## Calculate

| Expression | Result | |
|---|---|---|
| `7 / 2` | `3` | Two integers give an integer |
| `7 / 2.0` | `3.5` | |
| `1.5m + 1.5` | `3.0m` | `decimal` with `double` gives `decimal` |
| `7 % 4` | `3` | |
| `2 * -3` | `-6` | |
| `2 ^ 3` | `8.0` | Power. Always a `double` |
| `'order ' + 7` | `"order 7"` | Numbers are written in the culture of the thread |
| `Placed + 5` | `2026-03-06` | Days. Also `-` |
| `Placed + '0.12:30'` | `2026-03-01 12:30` | A `TimeSpan` as text |
| `Placed - date('2026-02-01')` | `28.00:00:00` | A `TimeSpan` |

`+`, `-` and `*` also [combine collections](expression-collections.md#combine).

## Compare

| Expression | Result | |
|---|---|---|
| `1 == 1.0` | `true` | Numbers of different types can be compared |
| `1 == '1'` | `ArgumentException` | Other types can't |
| `'a' != 'A'` | `true` | |
| `Coupon == null` | `true` | |
| `null < 1` | `true` | `null` is less than everything. Also `<=`, `>` and `>=` |
| `Status == 'Paid'` | `true` | An enum and its name, in the exact case |
| `Status != 'New'` | `ArgumentException` | Only `==` knows the names |
| `!(Status == 'New')` | `true` | Write this in its place |
| `2 between {1, 5}` | `true` | Both ends included |
| `'gift' in Tags` | `true` | A list, an array, or the keys of a dictionary |
| `Lines[0].Price in {7, 12.5}` | `false` | Unlike `==`, `in` needs the same type. With `12.5m`, it is `true` |
| `'web' in Seen` | `ArgumentException` | `Seen` is a `HashSet` |
| `Customer.Name is string` | `true` | `false` for `null` |
| `Customer.Name like 'a*'` | `true` | Upper and lower case don't matter |
| `Customer.Name matches 'd'` | `true` | A [regular expression](https://learn.microsoft.com/dotnet/standard/base-types/regular-expressions). Case matters, and a part is enough |

In a pattern of `like`, `*` is any text, `?` one character, `#` one digit, `[a-c]` one of these, and `[!a]` one other. The whole text has to match. An empty text or `null` doesn't match `*`.

:::caution[`matches` keeps its first pattern]
A parsed expression such as `Name matches #pattern` uses the first pattern it gets for all later calls. For a pattern that changes, call `T(System.Text.RegularExpressions.Regex).IsMatch(Name, #pattern)`.
:::

## Combine and choose

| Expression | Result | |
|---|---|---|
| `Coupon != null and Coupon.Length > 3` | `false` | The right side is evaluated only if it matters |
| `Status == 'Paid' or Coupon == null` | `true` | |
| `true xor true` | `false` | |
| `!true` | `false` | |
| `6 and 3` | `2` | With integers and enums, the four work on the bits |
| `Coupon ?? 'none'` | `"none"` | Both sides are always evaluated |
| `Lines.Count > 1 ? 'many' : 'one'` | `"many"` | |

`&&`, `||` and `not` are errors.

## Types and new objects

| Expression | Result | |
|---|---|---|
| `DateTime.IsLeapYear(2028)` | `true` | |
| `T(System.Math).Max(1, 2)` | `2` | |
| `T(System.TimeSpan).FromHours(1)` | `01:00:00` | |
| `new DateTime(2026, 3, 1)` | `2026-03-01` | |
| `new System.Uri('https://shop.example/a').Host` | `"shop.example"` | |
| `new Shop.ExpressionLanguage.Line(Product = 'tea').Product` | `"tea"` | `Name = value` sets a property after the constructor |
| `new int[] {1, 2}` | `{1, 2}` | |
| `new int[2]` | `{0, 0}` | |
| `@[System.Obsolete('old')].Message` | `"old"` | Creates an attribute |

The types of the C# keywords and `DateTime` have short names. `T(…)` takes any other: `T(Shop.Order, Shop)`, with the assembly if it may not be loaded yet. To give a type a short name, register it once:

<!-- snippet: expression-language-types title="Program.cs" -->
```csharp title="Program.cs"
TypeRegistry.RegisterType("OrderStatus", typeof(OrderStatus));
var paid = ExpressionEvaluator.GetValue(SomeOrder(), "Status == OrderStatus.Paid"); // true
```
<!-- endsnippet -->

In `app.config`, [`typeAliases`](xml-app-config.md) does the same.

## Variables and objects of the container

| Expression | Means |
|---|---|
| `#limit` | A variable. Upper and lower case matter |
| `#root` | The object that the expression started with |
| `#this` | The element inside `!{…}`, `?{…}`, `^{…}` and `${…}`. Elsewhere the same as `#root` |
| `@(orderService)` | An object of the container |
| `@(shop:orderService)` | An object of the container that is registered as `shop` |

Variables come from a dictionary:

<!-- snippet: expression-language-variables title="Program.cs" -->
```csharp title="Program.cs"
var variables = new Dictionary<string, object> { ["limit"] = 30m };
var large = ExpressionEvaluator.GetValue(order, "Lines[0].Price > #limit", variables); // false
```
<!-- endsnippet -->

- A variable that isn't in the dictionary throws a `KeyNotFoundException`. Without a dictionary, it is a `NullReferenceException`.
- In XML, `@(…)` asks the container of the file. In C# and in `[Value]`, it asks [`ContextRegistry.GetContext()`](xml-app-config.md).

## Assign

| Expression | Result | |
|---|---|---|
| `Coupon = 'SPRING'` | `"SPRING"` | |
| `(Coupon = 'SPRING'; Coupon.Length)` | `6` | Several steps. The last one is the result |
| `Lines[0].(Count = 5; Price * Count)` | `62.5m` | The same, for the object before the point. But `#this`, and names in `{…}` or in the arguments of a method, belong to the outer object |
| `(#half = #limit / 2; #half + 1)` | `16m` | Writes into the dictionary |

Assigning `{…}` to a property such as a `List<int>` adds to the list that is there. To replace its content, call `Clear()` first. An array is replaced.

## Order of evaluation

From first to last:

1. `.` `[…]` `(…)`
2. `!`, and `+` or `-` as a sign. `-2 ^ 2` is 4
3. `^`
4. `*` `/` `%`
5. `+` `-`
6. `==` `!=` `<` `<=` `>` `>=` `between` `in` `is` `like` `matches`
7. `and`
8. `xor`
9. `or`
10. `=` `??` `?:`

You can't write two operators of the lines 3, 6 or 10 in a row: `a ?? b ?? c` is a `SyntaxErrorException`. Write `(a ?? b) ?? c`. Only the branches of `?:` can hold another one.

## Limits

- A forgotten operator can go unnoticed: `Customer Name` means `Customer.Name`.
- A generic type works in `T(…)`, but not after `new`.
- An expression that is nested too deeply throws a `SyntaxErrorException` or an `InsufficientExecutionStackException`. With a stack of 1 MB, that takes more than 100 parentheses inside each other, or some hundred operators in a row.
