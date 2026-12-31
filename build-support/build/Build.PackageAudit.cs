using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Fallout.Common;
using Fallout.Common.IO;
using Fallout.Common.Tools.DotNet;
using Serilog;
using static Fallout.Common.Tools.DotNet.DotNetTasks;

// An audit of the solution can't see everything that an application gets. The SDK adds NETStandard.Library 2.0.3 to our
// netstandard2.0 builds, which hides the 1.6 version, with vulnerable packages, that a dependency may ask for. So this
// restores each packed package the way an application does: in a new project for each framework.
public partial class Build
{
    AbsolutePath PackageAuditDirectory => ArtifactsDirectory / "audit";

    Target AuditPackages => _ => _
        .Description("Fails on a known vulnerability in what a packed package brings an application, or in what SpringAir gets")
        .DependsOn(Pack)
        .Executes(() =>
        {
            // Pack doesn't clean artifacts/, so packages of earlier builds can be there too.
            var packageSuffix = $".{FullVersion}.nupkg";
            var packages = ArtifactsDirectory.GlobFiles("*" + packageSuffix);
            Assert.NotEmpty(packages, $"There is no package of version {FullVersion} in {ArtifactsDirectory}");

            PackageAuditDirectory.CreateOrCleanDirectory();
            WriteAuditConfiguration();

            var projects = new List<string>();
            foreach (var package in packages)
            {
                var id = package.Name[..^packageSuffix.Length];
                var frameworks = GetApplicationFrameworks(package);
                Assert.NotEmpty(frameworks, $"{package.Name} has no build for any framework");

                foreach (var framework in frameworks)
                {
                    var name = $"{id}.{framework}";
                    (PackageAuditDirectory / name / $"{name}.csproj").WriteAllText(
                        $"""
                         <Project Sdk="Microsoft.NET.Sdk">
                           <PropertyGroup>
                             <TargetFramework>{framework}</TargetFramework>
                           </PropertyGroup>
                           <ItemGroup>
                             <PackageReference Include="{id}" Version="[{FullVersion}]" />
                           </ItemGroup>
                         </Project>
                         """);
                    projects.Add(name);
                }
            }

            var solution = PackageAuditDirectory / "audit.slnx";
            WriteSolution(solution, projects.Select(x => $"{x}/{x}.csproj"));

            try
            {
                DotNetRestore(s => s
                    .SetProjectFile(solution)
                    .SetConfigFile(PackageAuditDirectory / "NuGet.config")
                    .SetVerbosity(DotNetVerbosity.quiet));
            }
            finally
            {
                // Half a gigabyte. 'dotnet nuget why' doesn't need it to tell which dependency brings a package.
                (PackageAuditDirectory / "packages").DeleteDirectory();
            }

            Log.Information("No known vulnerability in {Count} projects: {Projects}", projects.Count, projects);

            AuditSpringAir();
        });

    // CompileExamples leaves SpringAir out, so nothing else restores its projects. examples/Directory.Build.props makes
    // an advisory fail their restore.
    void AuditSpringAir()
    {
        var projects = (ExamplesDirectory / "Spring" / "SpringAir").GlobFiles("**/*.csproj");
        Assert.NotEmpty(projects, "SpringAir has no project");

        // Not in PackageAuditDirectory: NuGet would use the NuGet.config there, which is only for the packed packages.
        var solution = ArtifactsDirectory / "springair.slnx";
        WriteSolution(solution, projects.Select(x => Path.GetRelativePath(ArtifactsDirectory, x)));
        DotNetRestore(s => s
            .SetProjectFile(solution)
            .SetVerbosity(DotNetVerbosity.quiet));

        Log.Information("No known vulnerability in {Count} projects of SpringAir: {Projects}", projects.Count, projects.Select(x => x.NameWithoutExtension));
    }

    static void WriteSolution(AbsolutePath solution, IEnumerable<string> projectPaths)
    {
        solution.WriteAllLines(["<Solution>", .. projectPaths.Select(x => $"""  <Project Path="{x}" />"""), "</Solution>"]);
    }

    void WriteAuditConfiguration()
    {
        // The packages under test come from artifacts/ only, also when nuget.org already has the same version.
        (PackageAuditDirectory / "NuGet.config").WriteAllText(
            """
            <configuration>
              <packageSources>
                <add key="packed" value=".." />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="packed">
                  <package pattern="Spring.*" />
                </packageSource>
                <packageSource key="nuget.org">
                  <package pattern="*" />
                </packageSource>
              </packageSourceMapping>
              <auditSources>
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </auditSources>
            </configuration>
            """);

        // A package folder of its own, because the shared one could have another build of the same version. NU1900 and
        // NU1905 say that there was no vulnerability data, and then nothing was checked.
        (PackageAuditDirectory / "Directory.Build.props").WriteAllText(
            """
            <Project>
              <PropertyGroup>
                <RestorePackagesPath>$(MSBuildThisFileDirectory)packages</RestorePackagesPath>
                <NuGetAudit>true</NuGetAudit>
                <NuGetAuditMode>all</NuGetAuditMode>
                <NuGetAuditLevel>low</NuGetAuditLevel>
                <WarningsAsErrors>NU1900;NU1901;NU1902;NU1903;NU1904;NU1905</WarningsAsErrors>
              </PropertyGroup>
            </Project>
            """);

        // These keep the ones of the repository out.
        (PackageAuditDirectory / "Directory.Build.targets").WriteAllText("<Project />");
        (PackageAuditDirectory / "Directory.Packages.props").WriteAllText("<Project />");
    }

    // The frameworks that the package has a build for. An application can't target netstandard2.0, so .NET 8, which gets
    // that build, stands in for it.
    static IReadOnlyCollection<string> GetApplicationFrameworks(AbsolutePath package)
    {
        using var archive = ZipFile.OpenRead(package);
        return archive.Entries
            .Select(x => x.FullName.Split('/'))
            .Where(x => x is ["lib", _, _, ..])
            .Select(x => x[1] == "netstandard2.0" ? "net8.0" : x[1])
            .Distinct()
            .ToList();
    }
}
