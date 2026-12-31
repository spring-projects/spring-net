---
title: Loosely coupled events
description: The container connects the .NET event of one object with a method of another, and neither class knows the other.
---

Here, the container connects the event of one object with a method of another. Neither class knows the other, or Spring.NET.

## Run it

```sh
cd examples/Spring/Spring.IoCQuickStart.EventRegistry/src
dotnet run
```

```text
Publisher name: My event publisher
Subscriber 1 Event Handled: False
Subscriber 2 Event Handled: False
HandleClientEvents handler in subscriber handled event with args: Event 1 raised from My event publisher
Subscriber 1 Event Handled: True
Subscriber 2 Event Handled: False
```

## An event and a method

`MyEventPublisher` has a normal .NET event:

<<< @/examples/Spring/Spring.IoCQuickStart.EventRegistry/src/EventRegistry/MyEventPublisher.cs#event-registry-publisher+event-registry-event[MyEventPublisher.cs]

`MyEventSubscriber` has a method that fits it:

<<< @/examples/Spring/Spring.IoCQuickStart.EventRegistry/src/EventRegistry/MyEventSubscriber.cs#event-registry-subscriber[MyEventSubscriber.cs]

## Connect them

<<< @/examples/Spring/Spring.IoCQuickStart.EventRegistry/src/EventRegistry/Program.cs#event-registry-publish+event-registry-subscribe{2,5}[Program.cs]

`PublishEvents` makes the publisher known. `Subscribe` connects each event of such publishers with a method that has the same parameters and return type. Its name doesn't matter. If several fit, only one is connected.

- `NeverCall` and `FakeEventHandler` in the same class don't fit, so nothing calls them.
- The second subscriber isn't connected.
- `Subscribe` finds only publishers that are known already. The container keeps them alive, so use this for objects that live as long as the program.

If your classes may know Spring.NET, [events of the container](../container/events.md) need no `Subscribe`.

The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.IoCQuickStart.EventRegistry).
