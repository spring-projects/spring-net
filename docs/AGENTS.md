# Website and documentation

https://springframework.net is built from this folder with [Douze](https://github.com/sebastienros/douze), a .NET tool pinned in `.config/dotnet-tools.json`. There is no npm.

```
./build.cmd Docs                 # the whole site into docs/_site
dotnet douze serve -s docs       # pages as you write them, after Docs has run once
dotnet douze build -s docs       # a few seconds, when neither code nor samples changed
```

`Docs` (`build-support/build/Build.Documentation.cs`) first prepares what comes from the code: the samples in the pages, the XML schemas in `_content/xsd` and the assemblies in `_api` that both API references are made from. Then it fails on any warning that it doesn't list as tolerated, so a broken link, anchor or API name fails it. `.github/workflows/website.yml` publishes the result on pushes to `main`.

## Where things are

| Path | What |
|---|---|
| `_content/docs/4.x/` | The current documentation |
| `_content/docs/3.x/` | The manual of 3.x, converted from DocBook. An archive: repair what is broken, but don't improve or update its text |
| `_data/sidebars/4.x.yml` | The navigation. Add a new page here |
| `_data/redirects.yml` | Old addresses. A page that moves or goes away gets a line here |
| `_data/versions.yml`, `_data/theme.yml` | Versions, menu, footer, colours |
| `_content/assets/site.css`, `_includes/` | What differs from Douze's theme. `dotnet douze theme <file>` prints an original; replace as few as possible |

Never edit `_site`, `_api` or `_content/xsd`: they are build output.

## Writing a 4.x page

- **A page answers one question**, which its title and its first sentence name. Most need 300 to 800 words, and none more than 1,400. Split a page that grows past that.
- **The usual way comes first**, with a sample that runs. Alternatives and special cases follow, briefly.
- Write short sentences and plain words. Prefer a table or a list to a paragraph that enumerates.
- **Check every statement against the code**, not against the 3.x manual or an XML comment. Both are wrong in places.
- Describe only 4.x. What changed since 3.x belongs in `upgrade/`.
- Say what doesn't work, and where: on modern .NET, in async methods, on Linux.
- Copy no text, samples or images from the documentation of Spring for Java. Spring.NET is a separate project, so never present it as an official Spring one.
- Link API members as `[text](api:Full.Type.Name)`; the build checks the name. Where 4.x has no page about a topic yet, link to the 3.x page and say so.
- Every page also becomes a Markdown file for AI tools (`…/index.html.md`, listed in `/llms.txt`). It must make sense without tabs, colours and images.

### The way to show

| Task | Way |
|---|---|
| Describe objects | A `[Configuration]` class with `[ObjectDef]` methods, and the same in XML in a second tab. In `upgrade/`, XML comes first |
| Connect them | Constructor injection |
| Add behaviour | An attribute, an interceptor and `DefaultAdvisorAutoProxyCreator` |
| Transactions | `[Transaction]` with `tx:attribute-driven`. Warn about async methods |
| ADO.NET | The generic `AdoTemplate` with lambdas |
| Scheduling | Spring.Scheduling.Quartz4, or plain Quartz.NET if the jobs need no Spring objects |
| Generic Host, ASP.NET Core | The container as a service of the host, as in `container/host.md` |

### Samples

A sample is a region of a file in `test/Spring/Spring.Documentation.Tests`, where a test runs it. The page names the region, and `./build.cmd DocsSnippets` writes the code between the two markers:

```
<!-- snippet: quick-start-program title="Program.cs" {3} -->
<!-- endsnippet -->
```

- `a+b` puts two regions into one block. What follows the name goes to the first line of the code block; `{3}` highlights line 3 of the sample, so look at it again when the sample changes.
- A guide about an example shows regions of the files in `examples/`. The build compiles them, but nothing runs them, so run the example after a change.
- Edit the region, never the block in the page. The build server compares both and fails when they differ.
- A sample that needs a message broker, MSMQ or a distributed transaction is only compiled.
- Shell commands and small fragments that can't run by themselves are written in the page.

## Updating Douze

Read the release notes, run `Docs`, and look at the home page, a long page and an API page in light and dark. Then remove what the new version makes unnecessary:

- The links part of `FinishMarkdownCopies()` in `build-support/build/Build.Documentation.Snippets.cs`: 0.6.1 copies the links of a page into its Markdown copy as they are in the source.
- `.code .line.*` in `site.css`: 0.6.1 doesn't write the colours of marked lines to the stylesheet.
- `aliases` of the `highlight` step in `douze.yml`: 0.6.1 doesn't know the language `C#`, which examples in XML comments use.

Compare each file in `_includes/theme/` with the original, because it hides what the new version changed there.
