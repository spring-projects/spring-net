using System.Linq;
using Fallout.Common;
using Fallout.Common.IO;
using Fallout.Common.Tools.DotNet;
using static Fallout.Common.Tools.DotNet.DotNetTasks;

public partial class Build
{
    [Parameter] readonly bool TestFull = false;
    [Parameter] readonly bool TestIntegrationData = false;
    [Parameter] readonly bool TestIntegrationEms = false;
    [Parameter] readonly bool TestIntegrationNms = false;
    [Parameter] readonly bool TestIntegrationMsMq = false;

    AbsolutePath TestResultsDirectory => ArtifactsDirectory / "TestResults";

    Target Test => _ => _
        .DependsOn(Restore)
        .After(Compile)
        .Executes(() =>
        {
            var testTargets = GetActiveProjects()
                // The test projects only: Spring.Testing.NUnit and Spring.Testing.Microsoft are shipped libraries that
                // merely contain ".Test".
                .Where(x => x.Name.EndsWith(".Tests"))
                .Where(x => !x.Name.Contains(".Integration") || TestFull)
                .Where(x => !x.Name.Contains("Spring.Web.Conversation.NHibernate5.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Data.Integration.Tests") || TestIntegrationData)
                .Where(x => !x.Name.Contains("Spring.Messaging.Tests") || TestIntegrationMsMq || TestFull)
                .Where(x => !x.Name.Contains("Spring.Nms.Integration.Tests") || TestIntegrationNms || TestFull)
                .Where(x => !x.Name.Contains("Spring.Messaging.Ems.Integration.Tests") || TestIntegrationEms || TestFull)
                .Where(x => !x.Name.Contains("Spring.Services.Tests"))
                .Where(x => !x.Name.Contains("Spring.Template.Velocity.Castle.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Template.Velocity.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Web.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Web.Mvc5.Tests") || EnvironmentInfo.IsWin);

            foreach (var project in testTargets)
            {
                var results = TestResultsDirectory / project.Name;
                results.CreateOrCleanDirectory();

                DotNetTest(s =>
                {
                    s = s
                        .SetProjectFile(project.Path)
                        .SetConfiguration(Configuration)
                        .SetLoggers("trx")
                        .SetResultsDirectory(results)
                        .EnableNoRestore();

                    if (!EnvironmentInfo.IsWin)
                    {
                        s = s.SetFramework("net10.0");
                    }

                    return s;
                });

                // dotnet test succeeds without running anything when the project does not have the requested framework.
                Assert.NotEmpty(results.GlobFiles("*.trx"), $"No tests ran for {project.Name}");
            }
        });
}
