# AGENTS.md

Guidance for AI coding agents working in this repository. Human-facing documentation is in README.md.

Spring.NET ports the Java Spring Framework to .NET. Applications on .NET Framework and on modern .NET consume its strong-named packages, so compatibility and the dependencies it passes on weigh more here than in an application.

Two areas have their own file. Read it before you work there or decide something about them:

- `build-support/AGENTS.md`: the Fallout build, generated workflows, versioning, publishing, package READMEs and package validation.
- `docs/AGENTS.md`: the website and the documentation, how to write a page and its samples.

## Working here

- Do what the task asks. List other problems you notice at the end of your report and leave them for a change of their own.
- Weigh a finding or an objection from another agent on its evidence. Fix what holds; answer what doesn't with the reason, and carry on.
- When a test fails, fix the cause or report it. Ignoring, deleting or `#if`-ing out the test, marking it `[Explicit]`, loosening its assertion, or adding a broad `NoWarn` or `#pragma warning disable` only hides the defect.
- A bug fix comes with a test that fails without it.

## Build and test

```
./build.cmd            # Windows (build.sh on Linux/macOS); default target = Compile
./build.cmd Compile    # build Spring.Net.sln (+ examples, Windows only)
./build.cmd Test       # the default test suite
./build.cmd Pack       # NuGet packages into artifacts/, with the API compatibility check
./build.cmd VerifyFormatting   # whitespace of src/ and test/ against .editorconfig
./build.cmd Ci         # VerifyFormatting + Compile + Test + Pack + AuditPackages, what CI runs
```

A single test project runs on all its target frameworks unless you pass `-f`:

```
dotnet test --project test/Spring/Spring.Core.Tests/Spring.Core.Tests.csproj -c Debug
dotnet test --project test/Spring/Spring.Core.Tests/Spring.Core.Tests.csproj -c Debug -f net10.0 --filter "FullyQualifiedName~XmlObjectFactoryTests"
```

### How much to check

Run what the change calls for once, after the last edit; a pass holds until the code it covers changes. CI runs `Ci` on Windows and Linux and the integration tests on Linux for every PR to `main` that touches code, so a contained change needs no full local run.

| Change | Check |
|---|---|
| A page or a sample in `docs/` | `./build.cmd Docs`, and `Spring.Documentation.Tests` when a sample changed |
| Other documentation, agent guidance | No build or test, except for the README of Spring.Scheduling.Quartz4: `Spring.Scheduling.Quartz4.Tests` loads its XML snippet |
| Code in one library | Its test project, on every target framework; `--filter` to the fixtures that cover the change when the project is slow |
| `Spring.Core` behaviour that other projects build on | Also `./build.cmd Test` |
| Public API, package metadata | Also `./build.cmd Pack` |
| Dependencies of a `src/` project | Also `./build.cmd AuditPackages`, which packs first |
| A package only tests use | The test projects that use it |
| The build itself, `Directory.Build.props` or `.targets` | `./build.cmd Ci` |
| Code that only integration tests cover | The project's flag or target, see "Integration tests" |

Look further where a green suite proves little:

- **Runtime differences.** The tests run the `net472` and `net10.0` builds. The `netstandard2.0` build, which other runtimes get, is only compiled. Behaviour that differs between .NET Framework and modern .NET needs a test that runs on both.
- **Thread safety** in object creation, AOP invocation and transaction synchronization.
- **The expression grammar**, where a change can alter what existing configuration means.

`test/Spring/Spring.Benchmark` is for changes made for speed, or that add work to object creation, AOP invocation, expression evaluation or transaction synchronization.

### Tests

- NUnit 5 with the constraint model (`Assert.That`); the classic model doesn't compile here. `Spring.Testing.Microsoft.Tests` alone uses MSTest 4. Mocks use FakeItEasy.
- Tests run on Microsoft.Testing.Platform: a test project is an executable, and `Microsoft.NET.Test.Sdk` isn't used. `test/Directory.Build.props` and `.targets` set this up. `./build.cmd Test` writes a TRX file per project under `artifacts/TestResults/`.
- `ILog` in test projects is a global using alias for `Microsoft.Extensions.Logging.ILogger`.

### Integration tests

`Test` leaves out every `*.Integration.Tests` project and `Spring.Messaging.Tests`, so a green run says nothing about the code only they cover.

- `./build.cmd IntegrationTest` runs the SQL Server and ActiveMQ projects. They start their own containers through `test/Shared/`, so a running Docker daemon is all they need. CI runs their `net10.0` builds on Linux only: run it on Windows when a change matters to `net472`, or to `Spring.Data.NHibernate5.NestedTxSuspension.Integration.Tests`, which has no other build.
- `--test-integration-data`, `--test-integration-nms`, `--test-integration-ms-mq` (needs MSMQ) and `--test-full` add projects to `Test`.
- README.md "Running tests" has the environment variables, how to use a server you already run, and the `[Explicit]` MSDTC tests.

## Compatibility and dependencies

- **Public API is a contract.** `AssemblyVersion` is `major.minor.0.0`, so a patch release is a drop-in replacement that needs no new binding redirect. Within a major version, no public or protected member, signature, default, exception type or configuration semantic changes in a breaking way unless the task says so. An intended break gets a numbered entry in `BreakingChanges.txt`, under the current release heading, in the same commit.
- **A package version in a `src/` project is a floor every consumer inherits.** Raise one only for a vulnerability, a needed API or an end-of-life line, and then to the lowest version that does the job. `.github/dependabot.yml` lists the floors held on purpose. Packages for tests, and the tools that build the libraries and the website, can go to the latest.
- **Versions live in `Directory.Packages.props`**, and `PackageReference`s carry none. The one exception is `Quartz` in Spring.Scheduling.Quartz4, whose `VersionOverride` keeps it on 4.x while the central version stays on 3.x for Spring.Scheduling.Quartz3.
- **Multi-targeting.** Most libraries target `netstandard2.0;net472;net10.0`, and the web projects `net472` only. Use `$(TargetFullFrameworkVersion)` and `$(TargetModernFrameworkVersion)` instead of literal TFMs in `src/`. Handle framework differences with conditional `<Compile Remove>` and `<ItemGroup>` blocks in the csproj, or one polyfill, rather than `#if` at call sites. Key a condition to what it means (`'$(TargetFrameworkIdentifier)' == '.NETFramework'` or `NETFRAMEWORK`), never to "not netstandard".
- **Legacy serialization is the exception to that.** Each serialization constructor and `GetObjectData` has a `#if NET` guard around its `[Obsolete(Obsoletions...)]`, because `ObsoleteAttribute.DiagnosticId` exists only on modern .NET. The constants are in `src/Spring/Obsoletions.cs`.

## Code

- Projects depend on each other in the order Spring.Core, Spring.Aop, Spring.Data, then everything else.
- New Quartz work goes to Spring.Scheduling.Quartz4; Spring.Scheduling.Quartz3 is maintenance-only. Quartz4 compiles the types they share from the Quartz3 sources by link, with a `QUARTZ4` define for the differences, so an edit to a linked file changes both packages and needs both test projects.
- The expression parser is generated at compile time from `src/Spring/Spring.Core/Expressions/ExpressionGrammar.parlot.cs`, which needs the Roslyn of the .NET 10 SDK. Read the `README.md` beside it before you change the grammar: some quirks are kept on purpose, and `ExpressionGrammarTests` pins them.
- Warnings are errors in `src/` and `test/`. `Ci` fails on whitespace there that differs from `.editorconfig` (`VerifyFormatting`, whose error has the command that formats). The build doesn't check the rest, so follow `.editorconfig` (its `[src/...]` sections, except the one for line endings, came from the Roslyn repository and match nothing here) and the surrounding code yourself: no `this.` qualification, language keywords over BCL type names, `_camelCase` instance fields, `s_camelCase` static fields.
- Log with constant message templates and PascalCase placeholders (`log.LogDebug("Creating object '{ObjectName}'", name)`); analyzers reject anything else. Pass exceptions to the exception-first overloads, and wrap inherently dynamic text as `Log*("{Message}", text)`. Guard a call with `IsEnabled` only when evaluating its arguments is expensive, because templates already defer formatting.
- The documentation is Markdown in `docs/_content/docs/4.x`. When a change makes a page there untrue, correct the page in the same commit; a new feature gets a section or a page. The 3.x manual beside it is an archive.
- Every local build rewrites `ci.yml`, `integration.yml` and `publish.yml` in `.github/workflows/`, and `.fallout/build.schema.json`. Change the attributes in `build-support/build/Build.GitHubActions.cs` instead of the YAML; only `website.yml` is written by hand.

## Agent hazards

These facts have cost real debugging time.

- **Line endings and encodings.** Working trees can be CRLF. Edit tracked files with an editor or the Edit tool: a whole-file rewrite such as `sed -i` turns the diff into every line. `WebConversationStateTest.cs` is UTF-16, so grep and ripgrep sweeps miss its content.
- **Direct project builds need a configuration.** Output goes to `build/<Configuration>/<Project>/`. `dotnet build <csproj>` without `-c Debug` (or `Release`) writes to `build/<Project>/` instead, because `OutputPath` is computed before `Configuration` defaults, and tests then run stale DLLs. Solution builds are unaffected.
- **Examples.** `CompileExamples`, part of `Compile` and `Ci` on Windows, uses the full-framework MSBuild, which must be 18+ (VS 2026) for the SDK that `global.json` resolves. Without it, run `./build.cmd ci --skip CompileExamples` and check an example with `dotnet build <example>.sln -c Release`.
- **Culture-dependent tests.** `DateTimeFormatterTests` fails on a machine whose regional settings override the en-US formats. That failure isn't a regression.
- **Fallout versions.** `fallout.globaltool` in `.config/dotnet-tools.json` and `Fallout.Common` in `Directory.Packages.props` move together in one commit, by hand: Dependabot is told to ignore them. Fallout's NuGet 11.0.x line is abandoned and unlisted, so stay off it.

## Delegating work to agents

The subagents in `.claude/agents/` state in their frontmatter what each is for and which model it runs on. The orchestrating session owns design, decisions and integration; an agent gets a written packet and returns a report.

A packet gives the outcome, the limits and the check, and leaves the route to the agent. Only a packet for `spring-grunt` lists every edit. It states:

- the base sha and the branch (agents that write run in their own worktree);
- the outcome, and why it is wanted;
- the scope, and the shared files the agent must not edit;
- the decisions already made. Breaking API changes, new or re-versioned packages, and anything that widens what a configuration string or an expression can reach are decided there, because consumers inherit them. So is any warning suppression;
- the acceptance criteria, each one checkable, and any verification beyond "How much to check";
- the commit attribution line.

When a packet leaves one of those decisions open, the agent finishes the work that doesn't depend on it and reports the question with a recommendation. Smaller choices are the agent's, named in its report.

A review verdict is settled finding by finding: fix it, or record the evidence that it's wrong.

Agents already have this file in context, so a packet doesn't repeat it. Reports carry counts, conclusions and failing tails, not file dumps.
