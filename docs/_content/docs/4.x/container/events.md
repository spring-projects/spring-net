---
title: Publish events
description: Tell other objects that something happened, without knowing them.
---

An object publishes an event through the container, and every object that implements [`IApplicationEventListener`](api:Spring.Context.IApplicationEventListener) hears it.

The publisher asks for [`IApplicationEventPublisher`](api:Spring.Context.IApplicationEventPublisher):

<<< @/test/Spring/Spring.Documentation.Tests/Container/EventsTests.cs#events-publish{1,11}[OrderService.cs]

A listener gets every event of the container, and picks the ones it wants:

<<< @/test/Spring/Spring.Documentation.Tests/Container/EventsTests.cs#events-listener{5}[Warehouse.cs]

Nothing connects the two. It is enough that the listener is an object of the container:

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/EventsTests.cs#events-code{5,9}[OrderConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/events.xml#events-xml{2}[objects.xml]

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

<<< @/test/Spring/Spring.Documentation.Tests/Container/EventsTests.cs#events-registry-classes{3,10}[Payments.cs]

The container looks for a method with the parameters of the event, and connects the two. The name does not matter:

<<< @/test/Spring/Spring.Documentation.Tests/Container/EventsTests.cs#events-registry[Program.cs]

`Subscribe` connects only to objects that were passed to `PublishEvents` before. The container keeps those alive, so use this for singletons. `Unsubscribe` ends it. [Event registry](../guides/event-registry.md) shows a complete example.

In XML, the object that listens names the event and the object that raises it. No code calls `Subscribe` then:

<<< @/test/Spring/Spring.Documentation.Tests/Container/events-listener.xml#events-listener-xml{4-6}[objects.xml]
