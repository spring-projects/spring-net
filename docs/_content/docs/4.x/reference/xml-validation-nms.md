---
title: "XML: validation and nms"
description: The elements for validation rules and for listeners of NMS messages, with their defaults.
---

`http://www.springframework.net/validation` describes validation rules, and `http://www.springframework.net/nms` listeners for messages. In the tables, **bold** attributes are required.

## validation

[Validate objects](../container/validation.md) shows how to use them. The prefix here is `v`.

| Element | Valid if | Own attributes and defaults |
|---|---|---|
| `<v:required>` | The value isn't empty. `0`, `DateTime.MinValue` and `DateTime.MaxValue` count as empty | **`test`** |
| `<v:condition>` | The expression is `true` | **`test`** |
| `<v:regex>` | The whole text matches, or is empty. `null` and other types throw an `ArgumentException` | **`test`**, `expression`: the pattern. Without it, only empty text is valid. `<v:property name="Options" value="IgnoreCase"/>` sets options |
| `<v:validator>` | Your class says so | **`type`**, **`test`** |
| `<v:group>` | All rules in it are | `fast-validate`: `false` |
| `<v:any>` | At least one is | `fast-validate`: `true` |
| `<v:exclusive>` | Exactly one is | `fast-validate`: `true`. Leave it: with `false`, three valid rules count as valid |
| `<v:collection>` | Each element is | `context`: the collection. `validate-all`: `false` stops at the first invalid element. `fast-validate` is the opposite, and `validate-all` decides if both are there. `include-element-errors`: `false` |
| `<v:ref>` | Another validator is | **`name`**, `context`: the object to pass on |

- `test`, `when` and `context` are [expressions](expression-language.md).
- All of them accept `when`: if it isn't `true`, the rule is skipped and counts as valid, also in `<v:any>` and `<v:exclusive>`.
- In `<v:collection>`, `when` belongs to the collection and not to the element. A `context` that is `null` throws an `ArgumentException` all the same: put the `when` on a `<v:group>` around the collection.
- All except `<v:ref>` accept `id` and `parent`. The outer one needs an `id`. One with an `id` inside another is an object of its own.
- `fast-validate="true"` stops as soon as the result of the group is known.

Inside a rule stands what to do. In a group, write it before the nested rules:

| Element | When | Attributes |
|---|---|---|
| `<v:message>` | Invalid | **`id`** of the [text](../container/messages.md), **`providers`**: names of error lists, `when`. `<v:param value="…"/>`: an expression for `{0}` and so on. A comment inside it stops the start |
| `<v:exception>` | Invalid | **`throw`**: an expression such as `new System.ArgumentException('…')`, `when`. It can't use the properties of the object: a `ValidationException` is thrown instead |
| `<v:action>` | As your class decides | **`type`**: a class that derives from [`BaseValidationAction`](api:Spring.Validation.BaseValidationAction), `when`. `<v:property>` sets its properties |

## nms

[Receive messages](../integration/receive-messages.md) shows how to use it. A `<nms:listener-container>` holds the settings of the `<nms:listener>` elements in it:

| Attribute of the container | Default | |
|---|---|---|
| `acknowledge` | `auto` | Or `client`, `dups-ok`, `transacted` |
| `auto-startup` | `true` | Starts with the container of Spring.NET |
| `client-id` | | For durable subscriptions |
| `concurrency` | `1` | Sessions for each listener |
| `connection-factory` | `ConnectionFactory` | The name of the object. Note the capital letter |
| `container-custom-type` | | Your own class |
| `container-type` | `simple` | The only value |
| `destination-resolver` | | Finds a destination by its name |
| `destination-type` | `queue` | Or `topic`, `durableTopic`. See below |
| `error-handler` | | Gets exceptions of your code |
| `exception-listener` | | Gets exceptions of the connection |
| `max-recovery-time` | `10m` | How long it tries to connect again |
| `message-converter` | | [Converts](../integration/message-converters.md) the messages |
| `recovery-interval` | `5s` | The pause between two tries |

| Attribute of the listener | Default | |
|---|---|---|
| **`destination`** | | The name of the queue or topic |
| **`ref`** | | The object that gets the messages |
| `id` | | The name of its container object. There is one for each listener |
| `method` | | The method to call, such as `HandleMessage`. Always write it: without it, no method is called, unless the class implements `IMessageListener` or `ISessionAwareMessageListener` |
| `pubsub-domain` | `false` | `true` for a topic |
| `response-destination` | | Where the result of the method goes: a queue, or a topic if the container has `destination-type="topic"` |
| `selector` | | A filter of the broker |
| `subscription` | | No effect |

:::danger[For a topic, write `pubsub-domain="true"` on each listener]
`destination-type="topic"` alone isn't enough: the listener then waits at a *queue* of this name, without an error. With `durableTopic` alone, the start fails.

A durable subscription needs a name, which `<nms:listener>` can't set. Define the container as an [`<object>`](../integration/receive-messages.md#listen-to-a-topic) in its place.
:::
