using Fallout.Common;
using Fallout.Common.CI.GitHubActions;

// ci.yml, integration.yml and publish.yml are generated from these attributes: a local build rewrites them, so change
// them here, never in the YAML. website.yml is written by hand.
//
// Env carries the telemetry and logo opt-outs of build.ps1 and build.sh, because the generated steps call dotnet
// directly instead of the scripts.
//
// integration.yml is a workflow of its own because one attribute generates one workflow with the same targets on every
// image, and the Windows runners cannot run the Linux containers of the integration tests.
//
// publish.yml: the nuget.org trusted publishing policy is keyed to that file name and to the nuget environment, so the
// workflow name "publish" and EnvironmentName must not change. The release restores from nuget.org instead of the
// shared package cache (no CacheKeyFiles), and it is never cancelled.
[GitHubActions(
    "ci",
    GitHubActionsImage.WindowsLatest,
    GitHubActionsImage.UbuntuLatest,
    OnPushBranches = ["main"],
    OnPushExcludePaths = ["doc/**", "*.md", "website/**"],
    OnPullRequestBranches = ["main"],
    OnPullRequestExcludePaths = ["doc/**", "*.md", "website/**"],
    InvokedTargets = [nameof(Ci)],
    Env = ["DOTNET_CLI_TELEMETRY_OPTOUT: 1", "DOTNET_NOLOGO: 1"],
    ReadPermissions = [GitHubActionsPermissions.Contents],
    ConcurrencyCancelInProgress = true,
    TimeoutMinutes = 30)]
[GitHubActions(
    "integration",
    GitHubActionsImage.UbuntuLatest,
    OnPushBranches = ["main"],
    OnPushExcludePaths = ["doc/**", "*.md", "website/**"],
    OnPullRequestBranches = ["main"],
    OnPullRequestExcludePaths = ["doc/**", "*.md", "website/**"],
    InvokedTargets = [nameof(Compile), nameof(IntegrationTest)],
    Env = ["DOTNET_CLI_TELEMETRY_OPTOUT: 1", "DOTNET_NOLOGO: 1"],
    ReadPermissions = [GitHubActionsPermissions.Contents],
    ConcurrencyCancelInProgress = true,
    TimeoutMinutes = 30,
    PublishCondition = "always()")]
[GitHubActions(
    "publish",
    GitHubActionsImage.WindowsLatest,
    OnPushTags = ["v*.*.*"],
    InvokedTargets = [nameof(Test), nameof(Publish)],
    Env = ["DOTNET_CLI_TELEMETRY_OPTOUT: 1", "DOTNET_NOLOGO: 1"],
    WritePermissions = [GitHubActionsPermissions.IdToken],
    ReadPermissions = [GitHubActionsPermissions.Contents],
    EnvironmentName = "nuget",
    CacheKeyFiles = [])]
public partial class Build
{
    Target Ci => _ => _
        .DependsOn(Compile, Test, Pack)
        .Executes();
}
