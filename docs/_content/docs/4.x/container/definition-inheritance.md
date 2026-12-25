---
title: Share configuration between definitions
description: Write the values that several objects have in common once.
---

In code, objects share configuration through a method that creates them. In XML, a definition names a `parent` and takes over what that one says.

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: definition-inheritance-code title="MailConfiguration.cs" {10-11} -->
```csharp title="MailConfiguration.cs" {10-11}
[Configuration]
public class MailConfiguration
{
    [ObjectDef]
    public virtual Mailer InvoiceMail() => Create("invoices@shop.example");

    [ObjectDef]
    public virtual Mailer NewsMail() => Create("news@shop.example", port: 587);

    private static Mailer Create(string from, int port = 25)
        => new Mailer { Server = "mail.shop.example", Port = port, From = from };
}
```
<!-- endsnippet -->

:::

:::tab[XML]

<!-- snippet: definition-inheritance-xml title="objects.xml" {1,6,10} -->
```xml title="objects.xml" {1,6,10}
<object id="mail" abstract="true">
  <property name="Server" value="mail.shop.example" />
  <property name="Port" value="25" />
</object>

<object id="invoiceMail" type="Shop.Inheritance.Mailer, Shop" parent="mail">
  <property name="From" value="invoices@shop.example" />
</object>

<object id="newsMail" type="Shop.Inheritance.Mailer, Shop" parent="mail">
  <property name="From" value="news@shop.example" />
  <property name="Port" value="587" />
</object>
```
<!-- endsnippet -->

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
