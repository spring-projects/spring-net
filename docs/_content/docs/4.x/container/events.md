---
title: Publish events
description: Tell other objects that something happened, without knowing them.
---

An object publishes an event through the container, and every object that implements [`IApplicationEventListener`](api:Spring.Context.IApplicationEventListener) hears it.

The publisher asks for [`IApplicationEventPublisher`](api:Spring.Context.IApplicationEventPublisher):

<!-- snippet: events-publish title="OrderService.cs" {1,11} -->
```csharp title="OrderService.cs" {1,11}
public class OrderPlaced(int number) : ApplicationEventArgs
{
    public int Number => number;
}

public class OrderService(IApplicationEventPublisher events)
{
    public void Place(int number)
    {
        // ... save the order ...
        events.PublishEvent(this, new OrderPlaced(number));
    }
}
```
<!-- endsnippet -->

A listener gets every event of the container, and picks the ones it wants:

<!-- snippet: events-listener title="Warehouse.cs" {5} -->
```csharp title="Warehouse.cs" {5}
public class Warehouse : IApplicationEventListener
{
    public void HandleApplicationEvent(object sender, ApplicationEventArgs e)
    {
        if (e is OrderPlaced placed)
        {
            Console.WriteLine($"Packing order {placed.Number}");
        }
    }
}
```
<!-- endsnippet -->

Nothing connects the two. It is enough that the listener is an object of the container:

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: events-code title="OrderConfiguration.cs" {5,9} -->
```csharp title="OrderConfiguration.cs" {5,9}
[Configuration]
public class OrderConfiguration
{
    // The container itself.
    [Autowired]
    public IApplicationEventPublisher Events { get; set; }

    [ObjectDef]
    public virtual OrderService OrderService() => new OrderService(Events);

    [ObjectDef]
    public virtual Warehouse Warehouse() => new Warehouse();
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: events-xml title="objects.xml" {2} -->
```xml title="objects.xml" {2}
<!-- autowire passes the container itself as IApplicationEventPublisher. -->
<object id="orderService" type="Shop.Events.OrderService, Shop" autowire="constructor" />

<object id="warehouse" type="Shop.Events.Warehouse, Shop" />
```
<!-- endsnippet -->

:::

::::

## What to expect

- `PublishEvent` calls the listeners one after the other, on the thread of the publisher. It returns when all are done.
- When a listener throws, the others still run. Then the publisher gets an `ApplicationContextException`. It can name the wrong listener; the log has the real exception, as a warning.
- Nothing waits for an `async void` listener, and an exception in it can end the process. For work that takes long, put the event into a queue.
- Events stay in the process. To reach another one, [send a message](../integration/send-messages.md).

The container publishes two events of its own: `ContextRefreshedEventArgs` when it has started, and `ContextClosedEventArgs` when it is disposed. During the second, it no longer answers `GetObject`. If a listener throws then, the exception is only logged, and the objects of the container are still disposed. For code at these moments, [other ways](startup-and-shutdown.md) are shorter.

A [child container](index.md#give-it-a-parent) passes its events on to the parent, so the listeners of the parent hear them, too. The events of the parent don't reach the listeners of the child.

## Connect normal .NET events

The classes need not know Spring.NET at all:

<!-- snippet: events-registry-classes title="Payments.cs" {3,10} -->
```csharp title="Payments.cs" {3,10}
public class Payments
{
    public event EventHandler<PaymentArgs> Received;

    public void Receive(decimal amount) => Received?.Invoke(this, new PaymentArgs(amount));
}

public class Bookkeeping
{
    public void Book(object sender, PaymentArgs e) => Console.WriteLine($"Booked {e.Amount}");
}
```
<!-- endsnippet -->

The container looks for a method with the parameters of the event, and connects the two. The name does not matter:

<!-- snippet: events-registry title="Program.cs" -->
```csharp title="Program.cs"
context.PublishEvents(payments);
context.Subscribe(bookkeeping, typeof(Payments));
```
<!-- endsnippet -->

`Subscribe` connects only to objects that were passed to `PublishEvents` before. The container keeps those alive, so use this for singletons. `Unsubscribe` ends it. [Event registry](../guides/event-registry.md) shows a complete example.

In XML, the object that listens names the event and the object that raises it. No code calls `Subscribe` then:

<!-- snippet: events-listener-xml title="objects.xml" {4-6} -->
```xml title="objects.xml" {4-6}
<object id="payments" type="Shop.Events.Payments, Shop" />

<object id="bookkeeping" type="Shop.Events.Bookkeeping, Shop">
  <listener event="Received" method="Book">
    <ref object="payments" />
  </listener>
</object>
```
<!-- endsnippet -->
