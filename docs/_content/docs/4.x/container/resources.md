---
title: Load files and other resources
description: Give a class a file, an embedded resource or a web address, without the class knowing which.
---

A class asks for an [`IResource`](api:Spring.Core.IO.IResource) and reads its `InputStream`. The configuration says where the content is:

<!-- snippet: resources-class title="Terms.cs" {1,5} -->
```csharp title="Terms.cs" {1,5}
public class Terms(IResource file)
{
    public string Read()
    {
        using var reader = new StreamReader(file.InputStream);
        return reader.ReadToEnd();
    }
}
```
<!-- endsnippet -->

::::tabs[Configuration]

:::tab[Code]

<!-- snippet: resources-code title="TermsConfiguration.cs" {5-6,9} -->
```csharp title="TermsConfiguration.cs" {5-6,9}
[Configuration]
public class TermsConfiguration
{
    // The container itself.
    [Autowired]
    public IResourceLoader Files { get; set; }

    [ObjectDef]
    public virtual Terms Terms() => new Terms(Files.GetResource("file://~/terms.txt"));
}
```
<!-- endsnippet -->

:::

:::tab[XML]

The container turns the text into an `IResource`:

<!-- snippet: resources-xml title="objects.xml" {2} -->
```xml title="objects.xml" {2}
<object id="terms" type="Shop.Resources.Terms, Shop">
  <constructor-arg value="file://~/terms.txt" />
</object>
```
<!-- endsnippet -->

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

<!-- snippet: resources-register title="Program.cs" -->
```csharp title="Program.cs"
ResourceHandlerRegistry.RegisterResourceHandler("text", typeof(TextResource));
```
<!-- endsnippet -->

Now `text://…` creates a `TextResource`.
