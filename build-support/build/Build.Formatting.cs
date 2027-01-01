using Fallout.Common;
using Fallout.Common.Tooling;
using static Fallout.Common.Tools.DotNet.DotNetTasks;

public partial class Build
{
    // The command that formats. VerifyFormatting runs it with --verify-no-changes, which only checks.
    // --folder takes the files as they are, without a restore or a project, so also those of the web projects, which only
    // Windows can load. A folder has to end with a slash, or it matches no file and the check passes. Two files are left
    // out: WebConversationStateTest.cs is UTF-16, which git shows as binary, so a change to it can't be reviewed, and
    // FailAssemblyObjectDefinitionScannerTests.cs is Windows-1252, which formatting could re-encode.
    const string FormatCommand =
        "dotnet format whitespace . --folder --include src/ test/ " +
        "--exclude test/Spring/Spring.Web.Conversation.NHibernate5.Tests/Conversation/WebConversationStateTest.cs " +
        "test/Spring/Spring.Core.Tests/Context/Attributes/FailAssemblyObjectDefinitionScannerTests.cs";

    Target VerifyFormatting => _ => _
        .Description("Checks the whitespace of src and test against .editorconfig")
        .Before(Restore)
        .Executes(() =>
        {
            try
            {
                // Written out, because DotNet() would pass a string that is built before as a single argument.
                DotNet("format whitespace . --folder --include src/ test/ " +
                       "--exclude test/Spring/Spring.Web.Conversation.NHibernate5.Tests/Conversation/WebConversationStateTest.cs " +
                       "test/Spring/Spring.Core.Tests/Context/Attributes/FailAssemblyObjectDefinitionScannerTests.cs " +
                       "--verify-no-changes", workingDirectory: RootDirectory);
            }
            catch (ProcessException e)
            {
                Assert.Fail("Files are not formatted as .editorconfig says (in an older clone, files of src/ can merely " +
                            $"have CRLF still, which git doesn't show). To format them, run: {FormatCommand}", e);
            }
        });
}
