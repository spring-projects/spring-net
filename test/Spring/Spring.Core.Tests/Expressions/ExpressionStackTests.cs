using System.Diagnostics;
using System.Runtime.ExceptionServices;

using NUnit.Framework;

namespace Spring.Expressions;

/// <summary>
/// The parser near the end of the stack. A stack overflow ends the process, so the parsing runs in a process of its own:
/// this test starts its own assembly again, filtered to itself.
/// </summary>
[TestFixture]
public class ExpressionStackTests
{
    /// <summary>Set in the process that parses, to the file it writes when it is through.</summary>
    private const string ReportVariable = "SPRING_EXPRESSION_STACK_REPORT";

    [Test]
    public void TooDeepNestingDoesNotOverflowTheStack()
    {
        var report = Environment.GetEnvironmentVariable(ReportVariable);
        if (report != null)
        {
            ParseTooDeepInputs();
            File.WriteAllText(report, "done");
            return;
        }

        var directory = Path.Combine(Path.GetTempPath(), "spring-stack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            report = Path.Combine(directory, "report.txt");
            var exitCode = RunThisTestInItsOwnProcess(report, directory, out var output);

            Assert.That(exitCode, Is.Zero, output);
            Assert.That(File.Exists(report), Is.True, output);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static int RunThisTestInItsOwnProcess(string report, string directory, out string output)
    {
        var type = typeof(ExpressionStackTests);
        var arguments = $"--filter \"FullyQualifiedName={type.FullName}.{nameof(TooDeepNestingDoesNotOverflowTheStack)}\" --results-directory \"{directory}\"";

        // The test assembly is an executable of its own, and "dotnet" can also run it
        var host = Process.GetCurrentProcess().MainModule!.FileName;
        if (string.Equals(Path.GetFileNameWithoutExtension(host), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            arguments = $"\"{type.Assembly.Location}\" {arguments}";
        }

        var start = new ProcessStartInfo(host, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.EnvironmentVariables[ReportVariable] = report;

        using var process = Process.Start(start)!;
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            process.Kill();
            process.WaitForExit();
        }

        output = standardOutput.Result + standardError.Result;
        // the trace of a stack overflow has thousands of frames
        output = output.Length > 4000 ? output.Substring(0, 4000) : output;
        return process.ExitCode;
    }

    /// <summary>
    /// Parses inputs that are nested deeper than a 1 MB stack has room for. Where the parser gives up, throwing the
    /// error needs stack, and so does a garbage collection that starts there. This makes sure that both find it: a
    /// handler that runs at each throw takes 48 KB and collects. How much is left there depends on where on the stack
    /// the checks fall, so this repeats the parses, each time with 4 KB more of the stack taken ahead. On .NET Framework a
    /// passing check leaves far more stack than on modern .NET, so without the check on each level this fails on modern
    /// .NET only.
    /// </summary>
    private static void ParseTooDeepInputs()
    {
        string[][] shapes = [["(", ")"], ["f(", ")"], ["-(", ")"]];
        Thread parsing = null;
        EventHandler<FirstChanceExceptionEventArgs> atThrow = (_, _) =>
        {
            if (Thread.CurrentThread == parsing)
            {
                CollectWithStackTaken(48 * 1024);
            }
        };

        AppDomain.CurrentDomain.FirstChanceException += atThrow;
        try
        {
            for (var i = 0; i < 24; i++)
            {
                foreach (var shape in shapes)
                {
                    var input = string.Concat(Enumerable.Repeat(shape[0], 1000)) + "1"
                                + string.Concat(Enumerable.Repeat(shape[1], 1000));
                    var taken = i * 4096;
                    Exception exception = null;

                    parsing = new Thread(() => exception = ParseWithStackTaken(input, taken), 1024 * 1024);
                    parsing.Start();
                    parsing.Join();

                    Assert.That(exception, Is.TypeOf<SyntaxErrorException>());
                    Assert.That(exception.Message, Does.Contain("nested too deeply"));
                }
            }
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= atThrow;
        }
    }

    private static Exception ParseWithStackTaken(string input, int bytes)
    {
        Span<byte> taken = stackalloc byte[bytes + 1];
        try
        {
            Expression.Parse(input);
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
        finally
        {
            // read after the parse, so that the bytes stay taken during it
            GC.KeepAlive(taken[bytes]);
        }
    }

    private static void CollectWithStackTaken(int bytes)
    {
        Span<byte> taken = stackalloc byte[bytes];
        GC.Collect();
        GC.KeepAlive(taken[bytes - 1]);
    }
}
