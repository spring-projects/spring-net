using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fallout.Common;
using Fallout.Common.IO;
using Fallout.Common.Tooling;
using Fallout.Common.Tools.DotNet;
using Fallout.Solutions;
using Serilog;
using static Fallout.Common.Tools.DotNet.DotNetTasks;

public partial class Build
{
    [Parameter] readonly bool TestFull = false;
    [Parameter] readonly bool TestIntegrationData = false;
    [Parameter] readonly bool TestIntegrationNms = false;
    [Parameter] readonly bool TestIntegrationMsMq = false;

    AbsolutePath TestResultsDirectory => ArtifactsDirectory / "TestResults";

    // The integration test projects that provision their own SQL Server with Testcontainers (test/Shared/SqlServerTestEnvironment.cs).
    // They need a running Docker daemon, or a server named by the SPRING_TEST_SQLSERVER environment variable, and nothing else.
    static readonly string[] SqlServerIntegrationTestProjects =
    [
        "Spring.Data.Integration.Tests",
        "Spring.Data.NHibernate5.Integration.Tests",
        "Spring.Data.NHibernate5.NestedTxSuspension.Integration.Tests",
        "Spring.Scheduling.Quartz3.Integration.Tests",
    ];

    // The integration test project that provisions its own ActiveMQ broker with Testcontainers (test/Shared/ActiveMqTestEnvironment.cs).
    // It needs a running Docker daemon, or a broker named by the SPRING_TEST_ACTIVEMQ_BROKER_URI environment variable.
    const string NmsIntegrationTestProject = "Spring.Messaging.Nms.Integration.Tests";

    // Projects that target net472 only (no net10.0 build to run on Linux).
    static readonly string[] WindowsOnlyIntegrationTestProjects =
    [
        "Spring.Data.NHibernate5.NestedTxSuspension.Integration.Tests",
    ];

    static bool IsSqlServerIntegrationTestProject(Project project) => SqlServerIntegrationTestProjects.Contains(project.Name);

    static bool IsNmsIntegrationTestProject(Project project) => project.Name == NmsIntegrationTestProject;

    Target Test => _ => _
        .DependsOn(Restore)
        .After(Compile)
        .Executes(() =>
        {
            var testTargets = GetActiveProjects()
                // The test projects only: Spring.Testing.NUnit and Spring.Testing.Microsoft are shipped libraries that
                // merely contain ".Test", and a Microsoft.Testing.Platform run of a project without tests is an error.
                .Where(x => x.Name.EndsWith(".Tests"))
                // Integration tests need infrastructure, so they run only when asked for: --test-full for all of them, or one
                // flag for the projects behind it. (The four SQL Server projects and the NMS project also have the IntegrationTest
                // target.)
                .Where(x => !x.Name.Contains(".Integration")
                            || TestFull
                            || (TestIntegrationData && IsSqlServerIntegrationTestProject(x))
                            || (TestIntegrationNms && IsNmsIntegrationTestProject(x)))
                .Where(x => !x.Name.Contains("Spring.Web.Conversation.NHibernate5.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Messaging.Tests") || TestIntegrationMsMq || TestFull)
                .Where(x => !x.Name.Contains("Spring.Web.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !x.Name.Contains("Spring.Web.Mvc5.Tests") || EnvironmentInfo.IsWin)
                .Where(x => !WindowsOnlyIntegrationTestProjects.Contains(x.Name) || EnvironmentInfo.IsWin);

            RunTestProjects(testTargets);
        });

    // Runs the four SQL Server backed integration test projects and the ActiveMQ backed NMS one. Each starts its own container,
    // so a Docker daemon must be running (or SPRING_TEST_SQLSERVER and SPRING_TEST_ACTIVEMQ_BROKER_URI must name a server and a
    // broker). Unlike CI-only targets this one is meant to be run locally: ./build.cmd IntegrationTest
    Target IntegrationTest => _ => _
        .DependsOn(Restore)
        .After(Compile)
        .Produces(TestResultsDirectory)
        .Executes(() =>
        {
            var testTargets = GetActiveProjects()
                .Where(x => IsSqlServerIntegrationTestProject(x) || IsNmsIntegrationTestProject(x))
                .Where(x => !WindowsOnlyIntegrationTestProjects.Contains(x.Name) || EnvironmentInfo.IsWin);

            RunTestProjects(testTargets);
        });

    void RunTestProjects(IEnumerable<Project> testTargets)
    {
        var failedProjects = new List<string>();

        // Microsoft.Testing.Platform runs the modules of a multi-targeted project (net10.0 and net472) at the same time. Against
        // a server named by SPRING_TEST_SQLSERVER they would drop and recreate the same databases under each other, so they run
        // one after the other then. The same goes for a broker named by SPRING_TEST_ACTIVEMQ_BROKER_URI, whose queues the modules
        // would share. With a container per module (the default) there is nothing to share.
        var maxParallelModules = string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("SPRING_TEST_SQLSERVER"))
                                 && string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("SPRING_TEST_ACTIVEMQ_BROKER_URI"))
            ? System.Environment.ProcessorCount
            : 1;

        foreach (var project in testTargets)
        {
            // The repo runs tests on Microsoft.Testing.Platform (global.json), where the project goes in --project
            // rather than as a positional argument, which DotNetTest's settings cannot express. Each run also
            // writes a TRX file under artifacts/TestResults/<project>, so a red CI log has something to open.
            // The interpolated string has to go to DotNet() as is: its handler quotes each {hole}, a pre-built string
            // would be passed as a single argument.
            // A test run that does nothing for ten minutes hangs: it fails with the name of the test and a dump in the results
            // directory, instead of using up the job.
            var results = TestResultsDirectory / project.Name;
            var started = DateTime.UtcNow;
            try
            {
                if (EnvironmentInfo.IsWin)
                {
                    DotNet($"test --project {project.Path} --configuration {Configuration} --no-restore --no-progress --report-trx --results-directory {results} --max-parallel-test-modules {maxParallelModules} --hangdump --hangdump-timeout 10m --hangdump-type Mini");
                }
                else
                {
                    DotNet($"test --project {project.Path} --configuration {Configuration} --no-restore --no-progress --report-trx --results-directory {results} --framework net10.0 --hangdump --hangdump-timeout 10m --hangdump-type Mini");
                }
            }
            catch (ProcessException)
            {
                // Keep going so one red project does not hide the state of the others; the target still fails below.
                failedProjects.Add(project.Name);
                ReportHungTests(results, started);
            }
        }

        if (failedProjects.Count > 0)
        {
            throw new System.Exception("Test projects failed: " + string.Join(", ", failedProjects));
        }
    }

    // The output of a hung run does not name the tests that did not end, the log that HangDump writes beside the dump does.
    static void ReportHungTests(string results, DateTime since)
    {
        if (!Directory.Exists(results))
        {
            return;
        }

        // An earlier local run may have left its logs there.
        foreach (var hangLog in Directory.GetFiles(results, "*_hang.log").Where(x => File.GetLastWriteTimeUtc(x) >= since))
        {
            Log.Error("Tests that did not end, from {HangLog:l}:\n{Tests:l}", Path.GetFileName(hangLog), File.ReadAllText(hangLog));
        }
    }
}
