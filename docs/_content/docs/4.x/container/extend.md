---
title: Change objects as the container creates them
description: Write a post-processor that sees every new object, or one that changes the definitions before.
---

Write a class that implements [`IObjectPostProcessor`](api:Spring.Objects.Factory.Config.IObjectPostProcessor), and define it like any other object. The container then passes it every object that it creates.

This one gives a currency to all objects that ask for one:

<!-- snippet: extend-object title="CurrencyPostProcessor.cs" {9,13,16} -->
```csharp title="CurrencyPostProcessor.cs" {9,13,16}
public interface ICurrencyAware
{
    string Currency { set; }
}

public class CurrencyPostProcessor(string currency) : IObjectPostProcessor
{
    // After the properties are set, before the init method.
    public object PostProcessBeforeInitialization(object instance, string name)
    {
        if (instance is ICurrencyAware aware)
        {
            aware.Currency = currency;
        }

        return instance;
    }

    // After the init method.
    public object PostProcessAfterInitialization(object instance, string objectName) => instance;
}
```
<!-- endsnippet -->

The container uses what the methods return. That can be another object, such as a proxy.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: extend-configuration title="ShopConfiguration.cs" {5} -->
```csharp title="ShopConfiguration.cs" {5}
[Configuration]
public class ShopConfiguration
{
    [ObjectDef]
    public virtual CurrencyPostProcessor Currency() => new CurrencyPostProcessor("EUR");

    [ObjectDef]
    public virtual PriceList PriceList() => new PriceList();
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: extend-xml title="objects.xml" {1-3} -->
```xml title="objects.xml" {1-3}
<object type="Shop.Extending.CurrencyPostProcessor, Shop">
  <constructor-arg value="EUR" />
</object>

<object id="priceList" type="Shop.Extending.PriceList, Shop" />
```
<!-- endsnippet -->

:::

::::

## What to know

- Return the object that you got when there is nothing to change. If a method returns `null`, the creation fails with an `ObjectCreationException`.
- Several post-processors run in the order of their definitions. `IOrdered` has no effect on them.
- An object that a post-processor depends on is created before it, and is not passed to it. Give it few dependencies.
- In code, `[Autowired]` and `[Value]` stay `null` in the configuration class that creates a post-processor, without an error. Use a class of its own for it.
- What a [factory object](factories.md) makes gets only the second call, `PostProcessAfterInitialization`.
- The container calls it for prototypes on each request, from any thread. Keep no state in it.

To run code around the *calls* of a method, you need no post-processor of your own: [let the container create the proxies](../aspects/auto-proxy.md).

## Change definitions instead

An [`IObjectFactoryPostProcessor`](api:Spring.Objects.Factory.Config.IObjectFactoryPostProcessor) runs once, when all definitions are read and no normal object exists. This one makes every report lazy:

<!-- snippet: extend-factory title="LazyReports.cs" {9} -->
```csharp title="LazyReports.cs" {9}
public class LazyReports : IObjectFactoryPostProcessor
{
    public void PostProcessObjectFactory(IConfigurableListableObjectFactory factory)
    {
        foreach (var name in factory.GetObjectDefinitionNames())
        {
            if (name.EndsWith("Report") && factory.GetObjectDefinition(name) is IConfigurableObjectDefinition definition)
            {
                definition.IsLazyInit = true;
            }
        }
    }
}
```
<!-- endsnippet -->

Define it in the same way. The classes that replace `${…}` in [settings](settings.md) work like this.

- Do not call `GetObject` in it. The object would be created too early, before the post-processors for objects are there.
- Their order can be set: those with `IPriorityOrdered` run first, then those with `IOrdered`, then the rest.
