using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Fallout.Common;
using Fallout.Common.IO;
using Fallout.Common.Tooling;
using Fallout.Common.Tools.DotNet;
using Serilog;
using static Fallout.Common.Tools.DotNet.DotNetTasks;
using static Fallout.Common.Tools.Git.GitTasks;

// Builds https://springframework.net into docs/_site with Douze. docs/douze.yml says how the pages become a site; what
// comes from the code is prepared here: the samples, the XML schemas and the input of the API references.
public partial class Build
{
    // The release that the API reference of 3.x documents.
    const string ApiReference3Version = "3.1.0";

    AbsolutePath DocsDirectory => RootDirectory / "docs";
    AbsolutePath DocsContentDirectory => DocsDirectory / "_content";
    AbsolutePath DocsSiteDirectory => DocsDirectory / "_site";

    Target Docs => _ => _
        .Description("Builds the website into docs/_site")
        .DependsOn(DocsSnippets, DocsSchemas, DocsApi)
        .Executes(() =>
        {
            ProcessTasks.StartProcess("dotnet", "douze build -s docs --plain --warnings-as-errors", workingDirectory: RootDirectory)
                .AssertZeroExitCode();

            FinishMarkdownCopies();

            Log.Information("The website is in {Directory}. 'dotnet douze serve -s docs' shows it while you write", DocsSiteDirectory);
        });

    // The schemas are served at the addresses that schemaLocation attributes name. spring-objects.xsd is the newest
    // spring-objects-*.xsd.
    Target DocsSchemas => _ => _
        .Executes(() =>
        {
            var target = DocsContentDirectory / "xsd";
            target.CreateOrCleanDirectory();

            var schemas = (SourceDirectory / "Spring").GlobFiles("**/spring-*.xsd")
                .Where(x => !x.ToString().Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .Select(x => (File: x, Match: Regex.Match(x.Name, @"^(?<name>spring-\w+)-(?<version>[\d.]+)\.xsd$")))
                .Where(x => x.Match.Success)
                .ToList();
            Assert.NotEmpty(schemas);

            foreach (var schema in schemas)
            {
                File.Copy(schema.File, target / schema.File.Name);
            }

            foreach (var group in schemas.GroupBy(x => x.Match.Groups["name"].Value))
            {
                var newest = group.MaxBy(x => Version.Parse(x.Match.Groups["version"].Value));
                File.Copy(newest.File, target / (group.Key + ".xsd"));
            }
        });

    // The assemblies and XML files that docs/douze.yml makes the API references from.
    Target DocsApi => _ => _
        .Executes(() =>
        {
            CollectCurrentApi(DocsDirectory / "_api" / "4.x");
            Collect3xApi(DocsDirectory / "_api" / "3.x");
            RemoveUnresolvedReferences(DocsDirectory / "_api" / "3.x");
        });

    void CollectCurrentApi(AbsolutePath target)
    {
        // Spring.Scheduling.Quartz3 and Quartz4 have types of the same names, and one reference can't hold both.
        var projects = GetLibraryProjects(RootDirectory).Where(x => x.NameWithoutExtension != "Spring.Scheduling.Quartz3").ToList();
        BuildApi(RootDirectory, projects, AssemblyVersion, VersionPrefix);
        CollectApi(RootDirectory, projects, ["net10.0", "net472"], target);
    }

    // The packages of 3.x contain no XML documentation, so it is built from the source of the release. That source never
    // changes, so the result is kept.
    void Collect3xApi(AbsolutePath target)
    {
        var marker = target / $"v{ApiReference3Version}.txt";
        if (marker.FileExists())
        {
            Log.Information("The API of {Version} is already in {Directory}", ApiReference3Version, target);
            return;
        }

        var checkout = ArtifactsDirectory / "docs-api-3.x";
        checkout.CreateOrCleanDirectory();
        var archive = ArtifactsDirectory / "docs-api-3.x.zip";
        Git($"archive --format=zip --output={archive} v{ApiReference3Version} -- . :!doc :!website :!examples", workingDirectory: RootDirectory);
        ZipFile.ExtractToDirectory(archive, checkout);

        var version = Version.Parse(ApiReference3Version);
        // Spring.Messaging.Ems was not released with 3.x, and Spring.Template.Velocity.Castle has the types of
        // Spring.Template.Velocity again.
        var projects = GetLibraryProjects(checkout)
            .Where(x => x.NameWithoutExtension is not ("Spring.Messaging.Ems" or "Spring.Template.Velocity.Castle"))
            .ToList();
        BuildApi(checkout, projects, $"{version.Major}.{version.Minor}.0.0", ApiReference3Version);
        CollectApi(checkout, projects, ["net462"], target);

        File.WriteAllText(marker, $"Built from the tag v{ApiReference3Version} by the DocsApi target.");
        checkout.DeleteDirectory();
        archive.DeleteFile();
    }

    // A few comments of 3.x name something the compiler can't find, which is a warning of Douze and so fails Docs. The release
    // can't be corrected, so the name stays as code: in the text, or at the end of the remarks for a seealso of the member. In
    // 4.x such a comment fails the build of the library.
    static void RemoveUnresolvedReferences(AbsolutePath directory)
    {
        foreach (var file in directory.GlobFiles("*.xml"))
        {
            var document = XDocument.Load(file, LoadOptions.PreserveWhitespace);
            var references = document.Descendants()
                .Where(x => x.Name.LocalName is "see" or "seealso" && ((string)x.Attribute("cref"))?.StartsWith("!:", StringComparison.Ordinal) == true)
                .ToList();

            foreach (var reference in references)
            {
                var name = new XElement("c", ((string)reference.Attribute("cref"))["!:".Length..]);
                var member = reference.Parent;
                if (member.Name.LocalName != "member")
                {
                    reference.ReplaceWith(name);
                    continue;
                }

                reference.Remove();
                if (member.Element("remarks") is not { } remarks)
                {
                    member.Add(remarks = new XElement("remarks"));
                }

                remarks.Add(new XElement("para", "See also ", name, "."));
            }

            if (references.Count > 0)
            {
                document.Save(file, SaveOptions.DisableFormatting);
            }
        }
    }

    static IEnumerable<AbsolutePath> GetLibraryProjects(AbsolutePath root) =>
        (root / "src" / "Spring").GlobFiles("*/*.csproj").OrderBy(x => x.Name, StringComparer.Ordinal);

    // One build of a solution filter, so that each project is built once although others depend on it.
    static void BuildApi(AbsolutePath root, IReadOnlyCollection<AbsolutePath> projects, string assemblyVersion, string versionPrefix)
    {
        Assert.NotEmpty(projects);

        var filter = root / "artifacts" / "docs-api.slnf";
        filter.Parent.CreateDirectory();
        File.WriteAllText(filter, JsonSerializer.Serialize(new
        {
            solution = new
            {
                path = "../Spring.Net.sln",
                projects = projects.Select(x => root.GetRelativePathTo(x).ToString().Replace('/', '\\'))
            }
        }));

        DotNetBuild(s => s
            .SetProcessWorkingDirectory(root)
            .SetProjectFile(filter)
            .SetConfiguration(Configuration.Release)
            .SetAssemblyVersion(assemblyVersion)
            .SetFileVersion(versionPrefix)
            .SetVersionPrefix(versionPrefix)
            // The projects of 3.x write no XML files by themselves, and their comments have mistakes.
            .SetProperty("GenerateDocumentationFile", true)
            .SetProperty("TreatWarningsAsErrors", false)
            .SetVerbosity(DotNetVerbosity.quiet)
            .AddProcessAdditionalArguments("-consoleLoggerParameters:ErrorsOnly"));
    }

    static void CollectApi(AbsolutePath root, IEnumerable<AbsolutePath> projects, string[] frameworks, AbsolutePath target)
    {
        target.CreateOrCleanDirectory();
        foreach (var project in projects)
        {
            var name = project.NameWithoutExtension;
            var output = frameworks
                .Select(x => root / "build" / "Release" / name / x)
                .FirstOrDefault(x => (x / $"{name}.xml").FileExists());
            Assert.NotNull(output, $"{name} was not built for any of: {string.Join(", ", frameworks)}");

            foreach (var extension in new[] { "dll", "xml", "pdb" })
            {
                (output / $"{name}.{extension}").CopyToDirectory(target);
            }
        }
    }
}
