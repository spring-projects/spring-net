---
title: Create objects with a factory
description: Use static methods, methods of other objects and IFactoryObject when a constructor is not enough.
---

In code, call the factory in the method. In XML, name its method in `factory-method`:

<!-- snippet: factories-classes title="Connections.cs" -->
```csharp title="Connections.cs"
public static class Connections
{
    public static Connection Open(string address) => new Connection(address);
}

public class ConnectionPool
{
    public Connection Take() => new Connection("pool");
}
```
<!-- endsnippet -->

::::tabs[Call a factory]

:::tab[Code]

<!-- snippet: factories-code title="ConnectionConfiguration.cs" {2} -->
```csharp title="ConnectionConfiguration.cs" {2}
[ObjectDef]
public virtual Connection Orders() => Connections.Open("orders");
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: factories-xml title="objects.xml" {2,8} -->
```xml title="objects.xml" {2,8}
<!-- Connections.Open("orders") -->
<object id="orders" type="Shop.Factories.Connections, Shop" factory-method="Open">
  <constructor-arg name="address" value="orders" />
</object>

<!-- pool.Take() -->
<object id="pool" type="Shop.Factories.ConnectionPool, Shop" />
<object id="reports" factory-object="pool" factory-method="Take" />
```
<!-- endsnippet -->

For a static method, `type` is the class of the method, not of the result. For a method of another object, `factory-object` replaces `type`. `<constructor-arg>` holds the arguments of the method.

:::

::::

The method must be `public`. Its result is an object like any other: a singleton, which the container disposes. If the method doesn't exist, the start fails with `Cannot find matching factory method`.

If an object needs a new instance now and then, see [A new object each time](lifetimes.md#a-new-object-each-time).

## Write a factory object

When the creation needs settings of its own, implement [IFactoryObject](api:Spring.Objects.Factory.IFactoryObject). Many classes of Spring.NET are made this way:

<!-- snippet: factories-factory-object title="ConnectionFactory.cs" -->
```csharp title="ConnectionFactory.cs"
public class ConnectionFactory : IFactoryObject
{
    public string Address { get; set; }

    public object GetObject() => new Connection(Address);
    public Type ObjectType => typeof(Connection);
    public bool IsSingleton => true;
}
```
<!-- endsnippet -->

<!-- snippet: factories-factory-object-xml title="objects.xml" -->
```xml title="objects.xml"
<object id="archive" type="Shop.Factories.ConnectionFactory, Shop">
  <property name="Address" value="archive" />
</object>
```
<!-- endsnippet -->

| You ask for | You get |
|---|---|
| `archive` | What the factory makes, here a `Connection` |
| `&archive` | The `ConnectionFactory` itself |

- `IsSingleton` decides whether `GetObject()` runs once or each time.
- `GetObject()` must not return `null`.
- The container doesn't dispose what the factory makes. [AbstractFactoryObject](api:Spring.Objects.Factory.Config.AbstractFactoryObject) does it for a singleton that is `IDisposable`.
- An `<object>` that names the class of a factory object, and has no `parent`, must be a singleton. A factory object can be a [prototype](lifetimes.md) if a method returns it, if it is a scanned `[Component]`, or if a child of its definition says so: `archive` is then what a new factory makes.
- A lookup by type doesn't find what a prototype factory makes; ask for it by name.

### In a configuration class

A call of the method gives the factory itself, like `&archive`. Get what the factory makes through a property:

<!-- snippet: factories-code-factory-object title="FactoryConfiguration.cs" {8-10} -->
```csharp title="FactoryConfiguration.cs" {8-10}
[Configuration]
public class FactoryConfiguration
{
    [ObjectDef]
    public virtual ConnectionFactory Archive()
        => new ConnectionFactory { Address = "archive" };

    // What the factory makes. A call of Archive() gives the factory.
    [Autowired]
    public Connection ArchiveConnection { get; set; }

    [ObjectDef]
    public virtual Report Report() => new Report(ArchiveConnection);
}
```
<!-- endsnippet -->

This is only for factory objects that come with a library. For your own creation code, a normal method is enough.

## Pass a method as a delegate

In XML, [DelegateFactoryObject](api:Spring.Objects.Factory.Config.DelegateFactoryObject) makes a delegate of a method. Here `PriceTag` needs a `Func<decimal, decimal>`:

<!-- snippet: factories-delegate title="objects.xml" {5-9} -->
```xml title="objects.xml" {5-9}
<object id="discounts" type="Shop.Factories.Discounts, Shop">
  <constructor-arg name="percent" value="10" />
</object>

<object id="reduce" type="Spring.Objects.Factory.Config.DelegateFactoryObject, Spring.Core">
  <property name="DelegateType" value="System.Func&lt;decimal,decimal>" />
  <property name="TargetObject" ref="discounts" />
  <property name="MethodName" value="Reduce" />
</object>

<object id="priceTag" type="Shop.Factories.PriceTag, Shop">
  <constructor-arg name="reduce" ref="reduce" />
</object>
```
<!-- endsnippet -->

For a static method, set `TargetType` instead of `TargetObject`. In code, pass the method: `new PriceTag(discounts.Reduce)`.
