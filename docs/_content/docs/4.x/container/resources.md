---
title: Load files and other resources
description: Give a class a file, an embedded resource or a web address, without the class knowing which.
---

A class asks for an [`IResource`](api:Spring.Core.IO.IResource) and reads its `InputStream`. The configuration says where the content is:

<<< @/test/Spring/Spring.Documentation.Tests/Container/ResourcesTests.cs#resources-class{1,5}[Terms.cs]

::::tabs[Configuration]

:::tab[Code]

<<< @/test/Spring/Spring.Documentation.Tests/Container/ResourcesTests.cs#resources-code{5-6,9}[TermsConfiguration.cs]

:::

:::tab[XML]

The container turns the text into an `IResource`:

<<< @/test/Spring/Spring.Documentation.Tests/Container/resources.xml#resources-xml{2}[objects.xml]

:::

::::

## Name a resource

| Name | Where |
|---|---|
| `file://~/terms.txt` | A file in the folder of the program |
| `file://terms.txt`, `terms.txt` | A file in the current folder |
| `assembly://Shop/Shop.Texts/terms.txt` | An embedded resource: assembly, namespace, file |
| `config://spring/objects` | A section of `App.config` |
| `https://shop.example/terms.txt` | A download |
| `web://~/terms.txt` | A file of a [Web Forms application](../net-framework/web-forms.md); needs `Spring.Web` |

The container loads its XML files by the same names. Use `file://~/` for files that you deploy, because the current folder of a service or a test is often another one.

In a web application on .NET Framework, a name without a protocol is a `web://` name: `~/terms.txt` is in the root of the application.

An unknown protocol throws a `UriFormatException`.

## When it is not there

- A missing file throws a `FileNotFoundException` when `InputStream` is read.
- For a missing embedded resource, `InputStream` is `null`. The name is case-sensitive.
- An assembly that is not there throws a `FileNotFoundException` at once.

`Exists` tells you before, for files and embedded resources. Do not ask it about a download, because it uses up the only read. For `config://`, it is always `false`.

## Read it again

Each read of `InputStream` opens a new stream, which you dispose. Two resources can be read only once: a download, and an `InputStreamResource`, which wraps a stream of yours.

A download waits on the calling thread, and has no async method. Use `HttpClient` for anything but a small file at the start.

## Add a protocol

Write a class that derives from [`AbstractResource`](api:Spring.Core.IO.AbstractResource), with a constructor that takes the full name. Register it before the container starts:

<<< @/test/Spring/Spring.Documentation.Tests/Container/ResourcesTests.cs#resources-register[Program.cs]

Now `text://…` creates a `TextResource`.
