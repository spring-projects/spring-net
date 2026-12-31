---
title: Attributes
description: All attributes of Spring.NET, where each can stand, its defaults, and where it has no effect.
---

These are all attributes of Spring.NET. A "scanned class" is a class with `[Component]` or one like it, which the container finds [by scanning](../container/scanning.md).

In a container from XML, `[Autowired]`, `[Qualifier]`, `[Value]`, `[Required]`, `[PostConstruct]` and `[PreDestroy]` need [`<context:attribute-config/>` or `<context:component-scan>`](xml-context-aop-tx.md#context).

## Define objects

In `Spring.Context.Attributes`. [Configure in code](../container/code-configuration.md) shows them together.

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[Configuration]` | Class | The class has `[ObjectDef]` methods | |
| `[DependsOn("…")]` | Method | These objects are created first | No effect on a class |
| `[Import(typeof(…))]` | Configuration class | Adds other configuration classes | |
| `[ImportResource("…")]` | Configuration class | Adds XML files | `DefinitionReader`: a reader for another format |
| `[Lazy]` | Method, class | Creates the object when it is first used | `[Lazy(false)]` overrides `default-lazy-init` |
| `[ObjectDef]` | `virtual` method | The result is an object with the name of the method | `Names = "a,b"`, without spaces, adds two more names. `InitMethod`, `DestroyMethod` |
| `[Scope(…)]` | Method, class | `Singleton`, or a new object each time with `Prototype` | `Singleton`. `Request` and `Session` need Spring.Web and a scanned class. On an `[ObjectDef]` method [they don't work](../net-framework/web-scopes.md), and without Spring.Web they mean `Singleton` |

In `Spring.Stereotype`, for scanned classes:

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[Component("…")]` | Class | An object of this class | Name: the full name of the type. No effect on an interface |
| `[Controller]`, `[Repository]`, `[Service]` | Class | The same. The name tells people the role | As above |

Classes that derive from a class with one of these four are found too, and inherit its name. If the base class sets one, give each derived class an attribute of its own: otherwise one class replaces the other without an error.

## Connect objects

In `Spring.Objects.Factory.Attributes`. [Autowire by type](../container/autowiring.md) explains them. `[Autowired]`, `[Qualifier]` and `[Value]` work on private members too, but not on private constructors.

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[Autowired]` | Constructor, property, field, method | Injects objects by type | `Required = true`: the start fails without a match. With `false`, a property stays `null` and a method isn't called |
| `[Qualifier("…")]` | Class, `[ObjectDef]` method; property, field, parameter | Chooses among several objects of a type | Compares with `[Qualifier]` or [`<qualifier>`](xml-objects.md#parts-of-an-object) of the candidates. The name counts for one that has neither |
| `[Required]` | Property | The start fails if XML doesn't set it | XML only: on scanned classes and results of `[ObjectDef]`, the start always fails |
| `[Value("…")]` | Property, field, parameter of an `[Autowired]` member | An [expression](expression-language.md), or a [setting](../container/settings.md) with `${…}` | |

## Start and stop

In `Spring.Objects.Factory.Attributes`. See [Run code at start and at the end](../container/startup-and-shutdown.md).

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[PostConstruct]` | Method without parameters | Runs after the injection | With several, those of the base class first. In a class, the lowest `Order` first, and those without one last |
| `[PreDestroy]` | Method without parameters | Runs when the container is disposed | As above. Singletons only |

## Caching

In `Spring.Caching`. They need the aspects of [Cache results](../aspects/caching.md).

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[CacheParameter]` | Parameter | Stores the argument after the call | Can be repeated |
| `[CacheResult]` | Method | Returns a stored result | |
| `[CacheResultItems]` | Method | Stores each element of a result | Can be repeated |
| `[InvalidateCache]` | Method | Removes entries after the call | `CacheName`, `Keys`, `Condition`. Without `Keys`, all entries. Can be repeated |

The first three have `CacheName` and `Key`, which are required, `Condition` and `TimeToLive`. `Keys`, `Key` and `Condition` are expressions.

## Transactions and validation

| Attribute | On | Effect | Defaults and limits |
|---|---|---|---|
| `[Transaction]` | Method, class | Runs in a [transaction](../data/transactions.md) | `Required`, `ReadCommitted`, `Timeout = -1`, `ReadOnly = false`, `RollbackFor`, `NoRollbackFor`, `AsyncFlowOption`. Waits for [async methods](../aspects/async.md#transactions) with `TxScopeTransactionManager` only |
| `[Validated("…")]` | Parameter | Checks the argument with this [validator](../aspects/logging-and-validation.md) | Can be repeated |

`[Transaction]` is in `Spring.Transaction.Interceptor`, and [Propagation, isolation and rollback rules](../data/transaction-settings.md) explains its values. `[Validated]` is in `Spring.Validation`.

## Extend Spring.NET

| Attribute | On | Effect |
|---|---|---|
| `[NamespaceParser]` | Class | `Namespace` and `SchemaLocation` of [your own XML elements](../container/custom-namespaces.md) |
| `[ProxyIgnore]` | Interface | [Proxies](../aspects/proxies.md) don't implement this interface |

## Without effect

You can write these in your code, but they do nothing there: `[EventListener]`, `[RollbackRule]`, `[NoRollbackRule]`, and `[Dialog]` of Spring.Web. Use [events](../container/events.md), `RollbackFor` and `NoRollbackFor`.
