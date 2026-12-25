---
title: "XML: context, aop, tx and db"
description: The elements that switch on scanning, attributes, aspects, transactions and database providers in XML.
---

Each of these namespaces is a short form for object definitions. Declare the ones that you use. They need no registration:

```xml title="objects.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:context="http://www.springframework.net/context"
         xmlns:aop="http://www.springframework.net/aop"
         xmlns:tx="http://www.springframework.net/tx"
         xmlns:db="http://www.springframework.net/database">

</objects>
```

`aop` needs the package Spring.Aop, `tx` and `db` need Spring.Data. In the tables, **bold** attributes are required.

## context

| Element | Meaning |
|---|---|
| `<context:attribute-config/>` | Switches on `[Autowired]`, `[Value]`, `[PostConstruct]` and [others](attributes.md) for the objects of the container |
| `<context:component-scan>` | [Finds classes](../container/scanning.md) with `[Component]` and `[Configuration]` |

`<context:component-scan>` has these attributes:

| Attribute | Default | Meaning |
|---|---|---|
| **`base-assemblies`** | | Beginnings of assembly names, separated by commas without spaces. `""` scans all |
| `attribute-config` | `true` | Also does what `<context:attribute-config/>` does |
| `name-generator` | | A class that implements [`IObjectNameGenerator`](api:Spring.Objects.Factory.Support.IObjectNameGenerator). A wrong class is ignored without an error |

It contains any number of `<context:include-filter>` and then `<context:exclude-filter>`, each with:

| `type` | `expression` |
|---|---|
| `assignable` | The direct base class, or an interface |
| `attribute` | An attribute |
| `custom` | A class that implements [`ITypeFilter`](api:Spring.Context.Attributes.TypeFilters.ITypeFilter) |
| `regex` | A regular expression for the full type name |

A misspelt type is no error: a `custom` filter is then ignored, and `attribute` and `assignable` find nothing.

The scan also follows `default-lazy-init` and `default-autowire` of its file.

## aop

`<aop:config>` contains `<aop:advisor>` elements, and creates proxies for the objects they apply to:

| Element | Attribute | Default | Meaning |
|---|---|---|---|
| `<aop:config>` | `proxy-target-type` | `false` | `true`: the proxy [derives from the class](../aspects/proxies.md) |
| `<aop:advisor>` | **`advice-ref`** | | The advice |
| `<aop:advisor>` | **`pointcut-ref`** | | The [pointcut](../aspects/pointcuts.md). The schema doesn't require it, but the start fails without it |
| `<aop:advisor>` | `order` | the highest number | [The lowest is outermost](../aspects/auto-proxy.md#order) |
| `<aop:advisor>` | `id` | | The name of the advisor |

## tx

| Element | Attribute | Default | Meaning |
|---|---|---|---|
| `<tx:attribute-driven>` | `transaction-manager` | `transactionManager` | Switches on [`[Transaction]`](../data/transactions.md) |
| `<tx:attribute-driven>` | `proxy-target-type` | `false` | `true`: the proxy [derives from the class](../aspects/proxies.md) |
| `<tx:attribute-driven>` | `order` | the highest number | [The lowest is outermost](../aspects/auto-proxy.md#order) |
| `<tx:advice>` | **`id`** | | An advice with [rules by method name](../data/transactions.md), for `advice-ref`. The schema doesn't require the `id`, but the start fails without it |
| `<tx:advice>` | `transaction-manager` | `transactionManager` | The name of the transaction manager |

`<tx:advice>` contains `<tx:attributes>` with a `<tx:method>` for each rule. Without `<tx:attributes>`, it reads `[Transaction]`. [Propagation, isolation and rollback rules](../data/transaction-settings.md) explains the values:

| Attribute of `<tx:method>` | Default | Meaning |
|---|---|---|
| **`name`** | | The method. `*` at the start or the end |
| `isolation` | `ReadCommitted` | Or `Chaos`, `ReadUncommitted`, `RepeatableRead`, `Serializable`, `Snapshot`, `Unspecified` |
| `no-rollback-for` | | Exceptions, separated by commas |
| `propagation` | `Required` | Or `Mandatory`, `Nested`, `Never`, `NotSupported`, `RequiresNew`, `Supports` |
| `read-only` | `false` | |
| `rollback-for` | | Exceptions, separated by commas |
| `timeout` | `-1` | Seconds. `-1` is the default of the database |

The case of the values matters.

## db

| Element | Attribute | Meaning |
|---|---|---|
| `<db:provider>` | **`id`** | The name of the object |
| `<db:provider>` | **`provider`** | A [provider name](providers.md). The editor suggests only some of them |
| `<db:provider>` | **`connectionString`** | Can be a [setting](../container/settings.md): `${shop.connectionString}` |
| `<db:additionalProviders>` | **`resource`** | A file with [providers of your own](../data/providers.md) |

:::caution[Write `/database`, not `/db`]
With `http://www.springframework.net/db` as the namespace, the file doesn't load: `No XML schema is registered for the namespace`. Wrong capitals, such as `/Database` or `/AOP`, fail in the same way.
:::
