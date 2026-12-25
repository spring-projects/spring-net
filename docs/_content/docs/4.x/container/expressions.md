---
title: Use expressions
description: Calculate a value from text, in C# or in the configuration.
---

`ExpressionEvaluator` reads or sets a value of an object with an expression that is text. Use it for rules that must change without a new build. For everything else, C# is faster and checked by the compiler.

<!-- snippet: expressions-evaluate title="Program.cs" -->
```csharp title="Program.cs"
var total = Convert.ToDecimal(ExpressionEvaluator.GetValue(order, "Lines.!{Price * Count}.sum()"));
ExpressionEvaluator.SetValue(order, "Lines[0].Count", 3);
```
<!-- endsnippet -->

The names in an expression are the properties and fields of the first argument, here an order with `Lines`. Private ones work too, and upper and lower case do not matter. `sum()` of an empty list is a `double`, so convert the result instead of casting it.

## Use one often

Parsing is slow compared with evaluating, so keep the parsed expression:

<!-- snippet: expressions-rule title="DiscountRule.cs" {4,7} -->
```csharp title="DiscountRule.cs" {4,7}
public class DiscountRule(string condition)
{
    // Parsing is the slow part. Do it once.
    private readonly IExpression _condition = Expression.Parse(condition);

    public bool AppliesTo(Order order, decimal limit)
        => (bool) _condition.GetValue(order, new Dictionary<string, object> { ["limit"] = limit });
}
```
<!-- endsnippet -->

`new DiscountRule("Coupon != null and Lines.!{Price * Count}.sum() > #limit")` is a rule. `#limit` is a variable, which comes from the dictionary.

Several threads can use one parsed expression, unless it calls a method on objects, or with arguments, of different types. Then parse one for each thread.

## Use one in the configuration

In XML, write `expression` in place of `value`. `@(book)` is the object with the name `book`:

<!-- snippet: expressions-xml title="objects.xml" {3,7} -->
```xml title="objects.xml" {3,7}
<object id="book" type="Shop.Expressions.Prices, Shop">
  <property name="Net" value="10" />
  <property name="Gross" expression="10m * 1.25m" />
</object>

<object id="sale" type="Shop.Expressions.Prices, Shop">
  <property name="Net" expression="@(book).Net / 2" />
</object>
```
<!-- endsnippet -->

Such an expression has no object to start from, so it can't read the other properties of its own object.

On an object that is found by scanning, `[Value("10m * 1.25m")]` does the same, but not with `@(…)`: there, that asks `ContextRegistry.GetContext()` in place of this container, and fails with `No context registered` if there is none. Use `[Autowired]` for other objects. A `[Configuration]` class has C#, and needs no expressions.

## What you can write

| Expression | Is |
|---|---|
| `Customer`, `Lines[0].Price`, `Customer.ToUpper()` | Properties, indexes, methods |
| `Coupon == null ? 0 : 5`, `Coupon ?? 'none'` | Choices. Text has single quotes |
| `Lines.Count > 2 and !(Coupon == null)` | `and`, `or`, `!` |
| `Customer matches '^A.*'` | Also `like`, `in`, `between`, `is` |
| `Lines.?{Count > 1}`, `Lines.!{Product}` | The elements that match; one value of each element |
| `T(System.Math).Max(1, 2)`, `DateTime.Today` | Static members |

[Expression language](../../3.x/expressions/language-reference.md) has all of it, and [Expression collections](../../3.x/expressions/language-reference.md) the functions such as `sum()`.

You can add functions of your own:

<!-- snippet: expressions-extension title="Program.cs" -->
```csharp title="Program.cs"
var variables = new Dictionary<string, object>();
Expression.RegisterExtensionMethod("Gross", (decimal net, decimal rate) => net * (1 + rate), variables);
var gross = ExpressionEvaluator.GetValue(10m, "Gross(0.25m)", variables); // 12.50
```
<!-- endsnippet -->

## When it fails

| Exception | Reason |
|---|---|
| `SyntaxErrorException` | The text is no expression |
| `InvalidPropertyException` | There is no such property |
| `NullValueInNestedPathException` | A value on the way is `null` |
| `NullReferenceException` | A variable is used, but no dictionary was passed |
| `KeyNotFoundException` | The dictionary has no such variable |

The compiler does not check expressions, so test each one.

:::danger[Never evaluate text from users]
An expression can create objects and call any method, `T(System.IO.File).Delete(…)` included. There is no safe mode.
:::
