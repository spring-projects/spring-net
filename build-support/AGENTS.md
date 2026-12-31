# Build, versioning, publishing and packaging

`build-support/build` is the Fallout build, the maintained successor to NUKE. `build.cmd` and `build.sh` install the SDK that `global.json` pins if it is missing, then run it through the `fallout` local tool (`dotnet tool restore` + `dotnet fallout`).

## Generated workflows

The `[GitHubActions]` attributes in `build/Build.GitHubActions.cs` generate `ci.yml`, `integration.yml` and `publish.yml`, and every local build rewrites them. The actions these workflows use (`checkout`, `cache`, `setup-dotnet`, `upload-artifact`) are pinned to Fallout's defaults, so a Dependabot bump of one of them only lasts if the attribute's `CheckoutAction`, `CacheAction`, `SetupDotNetAction` or `UploadArtifactAction` carries it.

## Versioning

The git tag is the version authority (`v3.1.0` gives 3.1.0). `DetermineVersion()` in `build/Build.cs` sets the version facets, and the comments there say why `AssemblyVersion` is pinned to `major.minor.0.0` and why Compile, Pack and the examples get the same settings. What the code doesn't say:

- Don't set a bare `Version` property. It overrides the prefix and suffix, and silently drops the preview suffix.
- Any other MSBuild property that you pass to the compile and pack calls has to go to the examples call too, because the examples build `src/Spring` projects into the same output folder, and a difference makes them compile again.
- `InformationalVersion` is left to MSBuild so that SourceLink can append `+<sha>`.

## Publishing

- `publish.yml`, started by a `v*.*.*` tag, is the only workflow that pushes to nuget.org. It uses trusted publishing: the `Publish` target exchanges the job's OIDC token for a short-lived API key (`build/Build.Publish.cs`).
- The tag has to be a lightweight one (`git tag v<version> <sha>`). Fallout doesn't recognize an annotated tag: the run then builds a preview version, skips `Publish` and is green.
- The nuget.org policy is keyed to the file name `publish.yml` and to the `nuget` environment. Renaming or splitting that workflow, or changing its `EnvironmentName`, breaks publishing until the policy is updated. Without the `id-token: write` permission there is no OIDC token to exchange.
- The `NuGetApiKey` parameter is a manual override only. Don't bring back a `NUGET_API_KEY` secret.

## Package READMEs

Every packable project under `src/Spring` has a `README.md` next to its csproj, which `src/Directory.Build.props` packs as the NuGet readme. A new package needs one: what it does, `dotnet add package`, target frameworks, a minimal snippet whose types, members and XML are checked against the code, and links.

## XML documentation

Every package contains the XML files of its assemblies, which editors and the website show. `src/Directory.Build.props` turns them on, so a comment that isn't well-formed or names something that doesn't exist fails the build. So does a public member without a comment, except in the projects that suppress `CS1591` because they still have such members: Spring.Core, Spring.Data, Spring.Messaging.Nms and Spring.Testing.NUnit. Don't add it to another project.

## Package audit

`AuditPackages`, part of `Ci`, restores each packed package in a new project for each framework, as an application would, and fails when that brings a package with a known vulnerability. `build/Build.PackageAudit.cs` says what an audit of the solution misses.

It also restores the projects of SpringAir, so that an advisory for one of their packages fails it too. No other step does: `CompileExamples` leaves that solution out.

- The error names the project, such as `Spring.Data.NHibernate5.net8.0`. `dotnet nuget why <csproj> <package>` shows which dependency brings the package. The project of a packed package is `artifacts/audit/<name>/<name>.csproj`.
- A new advisory fails it without a change of ours, as it fails the restore of the solution.
- `Publish` doesn't run it. CI has audited the commit by the time it is tagged.

## Package validation

Pack compares each package with its 3.1.0 release (`PackageValidationBaselineVersion`) and the target frameworks of one package with each other.

- Accepted differences from the baseline are in each project's `CompatibilitySuppressions.xml`. Regenerate one with `dotnet pack <csproj> -c Release -p:ApiCompatGenerateSuppressionFile=true -p:AssemblyVersion=<major>.<minor>.0.0` and review the diff.
- A direct `dotnet pack` needs that `-p:AssemblyVersion`, which `./build.cmd Pack` passes by itself: the default 1.0.0.0 is below the baseline and fails with CP0003. Don't make the baseline conditional on `AssemblyVersion`, because Fallout's Restore passes no version and the baseline download would vanish.
- Never suppress a difference between two target frameworks of one package. A consumer moving between them would hit it. Spring.Messaging has validation off because its two builds expose different message types; see its csproj.
- Spring.Scheduling.Quartz4 has it off because 3.1.0 had no such package. Turn it on when the baseline moves to 4.0.0.
- The baseline has a gap, because 3.1.0 shipped `net462`, which no 4.0 asset is compatible with. Spring.Web, Spring.Web.Mvc5, Spring.Web.Conversation.NHibernate5 and Spring.Testing.NUnit get no baseline comparison (PKV006). For the other packages, the 3.1.0 `net462` asset is compared with the 4.0 `netstandard2.0` build, so no `net472` build is compared with 3.1.0. Review API changes there by hand. The gap closes when the baseline moves to 4.0.0, once that ships; then delete the 3.1.0 suppression files.
