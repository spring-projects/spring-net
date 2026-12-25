---
title: Validate objects
description: Describe the rules for an object once, outside its class, and get all errors with texts for the user.
---

Define a validator as an object of the container, inject it as an [`IValidator`](api:Spring.Validation.IValidator), and call `Validate`. It checks every rule and collects the errors:

<!-- snippet: validation-service title="OrderService.cs" {5-6,8} -->
```csharp title="OrderService.cs" {5-6,8}
public class OrderService(IValidator orderValidator)
{
    public void Place(Order order)
    {
        var errors = new ValidationErrors();
        if (!orderValidator.Validate(order, errors))
        {
            throw new ValidationException("The order has errors.", errors);
        }

        // ... save the order ...
    }
}
```
<!-- endsnippet -->

A rule is an [expression](expressions.md) on the object that you validate. `when` says when the rule applies:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: validation-code title="OrderConfiguration.cs" {5,9-12} -->
```csharp title="OrderConfiguration.cs" {5,9-12}
[Configuration]
public class OrderConfiguration
{
    [ObjectDef]
    public virtual IValidator OrderValidator() => new ValidatorGroup
    {
        Validators =
        {
            new RequiredValidator("Customer", when: null)
            {
                Actions = { new ErrorMessageAction("customer.required", "order") }
            },
            new ConditionValidator("Ships >= Placed", when: "Ships != null")
            {
                Actions = { new ErrorMessageAction("ships.tooEarly", "order") }
            }
        }
    };

    [ObjectDef]
    public virtual OrderService OrderService() => new OrderService(OrderValidator());
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: validation-xml title="objects.xml" {2,5,8} -->
```xml title="objects.xml" {2,5,8}
<objects xmlns="http://www.springframework.net"
         xmlns:v="http://www.springframework.net/validation">

  <v:group id="orderValidator">
    <v:required test="Customer">
      <v:message id="customer.required" providers="order" />
    </v:required>
    <v:condition test="Ships >= Placed" when="Ships != null">
      <v:message id="ships.tooEarly" providers="order" />
    </v:condition>
  </v:group>

  <object id="orderService" type="Shop.Validation.OrderService, Shop">
    <constructor-arg ref="orderValidator" />
  </object>

</objects>
```
<!-- endsnippet -->

:::

::::

Data annotations are simpler when the rules belong to the class. Use validators when rules differ by situation, come from the configuration, or are about classes that you cannot change.

## Choose a rule

| XML | Class | Passes when |
|---|---|---|
| `v:condition` | `ConditionValidator` | The expression is `true` |
| `v:required` | `RequiredValidator` | There is a value. `null`, blank text, `0`, `DateTime.MinValue` and `DateTime.MaxValue` are none; `false` and an empty list are values |
| `v:regex` | `RegularExpressionValidator` | The whole text matches the property `Expression`, or is empty. `null` throws an `ArgumentException` |
| `v:validator type="…"` | Your own | See below |

In XML, `expression` sets the pattern: `<v:regex test="Code" expression="[A-Z]{2}">`. The namespace `Spring.Validation.Validators` also has rules for e-mail addresses, URLs, credit cards and ISBNs.

:::caution[These rules are strict]
- `EmailValidator` refuses addresses with a `+`, and domains such as `.online` that end in more than four letters.
- `UrlValidator` refuses a port, capital letters in the host, and a query without a path.
- `CreditCardValidator` needs a `CardType`, such as `Visa`. Without one, it throws an `ArgumentException`.
:::

## Combine rules

| XML | Class | Passes when |
|---|---|---|
| `v:group` | `ValidatorGroup` | All pass |
| `v:any` | `AnyValidatorGroup` | At least one passes |
| `v:exclusive` | `ExclusiveValidatorGroup` | Exactly one passes |
| `v:collection` | `CollectionValidator` | All pass for each element of a list |
| `v:ref` | `ValidatorReference` | The validator with that name passes |

A `v:group` checks all its rules, so that the user sees every error. With `fast-validate="true"`, it stops at the first.

For a list, `context` names it. The rules inside are about one element:

<!-- snippet: validation-collection title="objects.xml" {4} -->
```xml title="objects.xml" {4}
<objects xmlns="http://www.springframework.net"
         xmlns:v="http://www.springframework.net/validation">

  <v:collection id="linesValidator" context="Lines" validate-all="true" include-element-errors="true">
    <v:condition test="Count > 0">
      <v:message id="line.count" providers="lines">
        <v:param value="Product" />
      </v:message>
    </v:condition>
  </v:collection>

</objects>
```
<!-- endsnippet -->

Set both attributes. Without `validate-all="true"` (or `fast-validate="false"`, which means the same), the check stops at the first wrong element. Without `include-element-errors`, the messages of the elements are lost. `<v:ref name="linesValidator" />` adds this check to a group.

## Show the errors

A message has a key and one or more *providers*. A provider is a name that you choose for a place where errors are shown, such as a part of a form. The [message source](messages.md) of the container turns the keys into texts:

<!-- snippet: validation-messages title="Program.cs" -->
```csharp title="Program.cs"
IList<string> texts = errors.GetResolvedErrors("lines", context.MessageSource);
```
<!-- endsnippet -->

`v:param` above puts the name of the product into the text, at `{0}`. A key without a text throws a `NoSuchMessageException`. `GetErrors("lines")` returns the messages without their texts: `Id` is the key, and `Parameters` has the values.

## Pass values to the rules

A rule can use variables, such as `Lines.Count <= #maxLines`. In XML, `<` is written as `&lt;`.

<!-- snippet: validation-parameters title="Program.cs" -->
```csharp title="Program.cs"
var parameters = new Dictionary<string, object> { ["maxLines"] = 3 };
bool valid = validator.Validate(order, parameters, errors);
```
<!-- endsnippet -->

## Write a rule

<!-- snippet: validation-own title="EvenNumberValidator.cs" -->
```csharp title="EvenNumberValidator.cs"
public class EvenNumberValidator : BaseSimpleValidator
{
    protected override bool Validate(object value) => (int) value % 2 == 0;
}
```
<!-- endsnippet -->

It gets the value of the `test` expression:

<!-- snippet: validation-own-xml title="objects.xml" {4} -->
```xml title="objects.xml" {4}
<objects xmlns="http://www.springframework.net"
         xmlns:v="http://www.springframework.net/validation">

  <v:validator id="pairsValidator" type="Shop.Validation.EvenNumberValidator, Shop" test="Count">
    <v:message id="line.pairs" providers="lines" />
  </v:validator>

</objects>
```
<!-- endsnippet -->

One validator serves all threads, so keep no state in it. Validation is synchronous: a rule that must ask a database or a web service belongs in your own code.

## Validate elsewhere

- `[Validated("orderValidator")]` on a parameter checks it before the method runs: [Log and validate calls](../aspects/logging-and-validation.md).
- Web Forms pages have controls that show the errors: [Validate forms](../net-framework/web-forms-validation.md).
