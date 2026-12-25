---
title: "XML: objects"
description: Every element and attribute of an objects file, with the default, and what the schema allows but the container ignores.
---

These are the elements and attributes of the namespace `http://www.springframework.net`. [Configure in XML](../container/xml-configuration.md) shows how a file is built. The order of the elements inside an `<object>` is fixed: `<description>`, then those of the table [below](#parts-of-an-object).

## The file

`<objects>` sets defaults for its file:

| Attribute | Default | Applies to |
|---|---|---|
| `default-autowire` | `no` | `autowire` |
| `default-autowire-candidates` | all | `autowire-candidate`. Names with `*`, separated by commas without spaces |
| `default-dependency-check` | `none` | `dependency-check` |
| `default-destroy-method` | | `destroy-method`. A missing method is ignored |
| `default-init-method` | | `init-method`. A missing method is an error |
| `default-lazy-init` | `false` | `lazy-init` |
| `default-merge` | `false` | Nothing. Write `merge="true"` on each collection |

It contains:

| Element | Attributes | Meaning |
|---|---|---|
| `<alias>` | `name`, `alias` | A second name for an object. If the object is missing, only the use of the alias fails |
| `<description>` | | Text for people. Also allowed in an `<object>` |
| `<import>` | `resource` | Another [file](../container/resources.md). Relative to this one |
| `<object>` | See below | |

## `<object>`

The value `default` means: as the attribute of `<objects>` says.

| Attribute | Default | Meaning |
|---|---|---|
| `abstract` | `false` | `true`: [only a template](../container/definition-inheritance.md) for others |
| `autowire` | `default` | `no`, `byName`, `byType`, `constructor` or `autodetect`: [autowiring](../container/autowiring.md). `byName` and `byType` leave a property without a match as it is |
| `autowire-candidate` | `default` | `false` hides it from `[Autowired]` and `constructor`. Not from `byType` |
| `depends-on` | | Objects to create first. Separated by commas or spaces |
| `dependency-check` | `default` | `none`, `simple` (values), `objects` (also collections) or `all`: the start fails if such a property isn't set |
| `destroy-method` | | Called when the container is disposed. Not for prototypes, nor for an inner `<object>` whose class isn't `IDisposable` |
| `factory-method` | | Creates the object: a static method of `type`, or a method of `factory-object`. See [factories](../container/factories.md) |
| `factory-object` | | The object that has the `factory-method` |
| `id` | | The name. Unique in the file |
| `init-method` | | Called when all is injected. `""` switches the default of the file off |
| `lazy-init` | `default` | `true`: created at first use |
| `name` | | More names, separated by commas or spaces. Without `id`, the first one is the name. Without both, it is `Shop.Order#0` |
| `parent` | | The definition to [inherit from](../container/definition-inheritance.md) |
| `primary` | `false` | `true`: preferred among several candidates. Not by `byType` |
| `scope` | | `application`, `session` or `request`: with [Spring.Web](../net-framework/web-scopes.md) only. Elsewhere, the object is a singleton |
| `singleton` | `true` | `false`: [a new object each time](../container/lifetimes.md) |
| `type` | | The class and its assembly |

## Parts of an object

| Element | Attributes | Meaning |
|---|---|---|
| `<constructor-arg>` | `name`, or `index` from 0, and `type`. `value`, `ref` or `expression` | An [argument](../container/injection.md). `type`, such as `int`, helps to choose among constructors, and is ignored with `name`. `name` with `index` is an error |
| `<property>` | `name`. `value`, `ref` or `expression` | `Address.City` sets a property of a property |
| `<lookup-method>` | `name`, `object` | A `virtual` or abstract method that returns [a new object](../container/lifetimes.md) |
| `<replaced-method>` | `name`, `replacer` | Calls an [`IMethodReplacer`](api:Spring.Objects.Factory.Support.IMethodReplacer) in place of a `virtual` method. For an `int` or another value type, it must return exactly this type, and not `null`. Needs an `<arg-type match="…">` for each parameter: without them, nothing is replaced and there is no error. Also replaces methods whose name only ends with `name` |
| `<listener>` | `event`, `method` | Connects a [.NET event](../container/events.md) of the `<ref>` in it. `event` is a name or a regular expression, and all events without it. Write several as `^(Opened\|Closed)$`: without the brackets the start fails, and without `^` and `$` a part of the name is enough. `method="On${event}"` works |
| `<meta>` | `key`, `value` | A note for code that reads definitions |
| `<qualifier>` | `value`, `type` | For [`[Qualifier]`](attributes.md#connect-objects). `type` is another attribute class, and `<attribute key="…" value="…">` one of its properties |

If one element has several of `value`, `ref` and `expression`, the first in this order wins.

## Values

One of these stands inside `<property>`, `<constructor-arg>`, `<entry>`, or a collection:

| Element | Attributes | Meaning |
|---|---|---|
| `<value>` | `type` | Text. `type` is for a property of the type `object`. Only spaces become `""`, unless you write `xml:space="preserve"` |
| `<ref>` | `object`, `local` or `parent` | Another object. `local`: in the same file, which the schema checks. `parent`: in the parent container. In a `<listener>`, `type` is a class with static events |
| `<idref>` | `object` or `local` | The name of an object, as text. Only `local` is checked |
| `<expression>` | `value` | An [expression](expression-language.md). A `<property>` in it sets its `Context` or `Variables` |
| `<null>` | | `null` |
| `<object>` | As above | An object without a name |
| `<list>` | `element-type`, `merge` | A list or an array |
| `<set>` | `element-type`, `merge` | For `ICollection` and `IEnumerable`. [Not for `HashSet`](../container/collections-and-values.md) |
| `<dictionary>` | `key-type`, `value-type`, `merge` | With `<entry>`: `key`, `key-ref` or a `<key>` in it; `value`, `value-ref`, `expression` or a value in it |
| `<name-values>` | `merge` | A `NameValueCollection`, with `<add key="…" value="…">`. `delimiters=";,"` splits the value |

`merge="true"` adds to the [collection of the parent](../container/definition-inheritance.md). Its default is `false`.

[Collections and values](../container/collections-and-values.md) has samples.
