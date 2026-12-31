---
title: Share configuration between definitions
description: Write the values that several objects have in common once.
---

In code, objects share configuration through a method that creates them. In XML, a definition names a `parent` and takes over what that one says.

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/DefinitionInheritanceTests.cs#definition-inheritance-code{10-11}[MailConfiguration.cs]

:::

:::tab[XML]

<<< @/test/Spring/Spring.Documentation.Tests/Container/definition-inheritance.xml#definition-inheritance-xml{1,6,10}[objects.xml]

`mail` is a template: `abstract="true"` keeps the container from creating it. A definition without a type is always a template, but say so for the reader. A normal object can be a parent, too.

:::

::::

## What a child takes over in XML

| Part of the definition | In the child |
|---|---|
| Type, factory method, `init-method`, `destroy-method` | From the parent, unless the child has its own |
| Properties | From both; for the same one, the child wins |
| Constructor arguments | The same, if they have a `name` or an `index`. Without one, both are passed |
| `depends-on` | From both |
| Lists and dictionaries | The child replaces them. With `merge="true"` on the `<list>` of a property, it adds to them; a constructor argument with a `name` is always replaced |
| Lifetime, `lazy-init`, `autowire` | Not taken over |

:::caution[Say the lifetime again]
The child of a prototype is a singleton, unless it has `singleton="false"` itself.
:::

`GetObject("mail")` does not fail, although `mail` is abstract. It returns the definition, not a `Mailer`.
