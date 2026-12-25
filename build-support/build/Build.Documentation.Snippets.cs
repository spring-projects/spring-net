using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Fallout.Common;
using Fallout.Common.IO;
using Serilog;

// Copies the samples of the documentation into the pages that show them. A sample is a region of a file in
// test/Spring/Spring.Documentation.Tests, where it runs as a test, or in examples/, for the guides about them:
//
//   #region quick-start-greeter            <!-- #region quick-start-objects -->
//   #endregion                             <!-- #endregion -->
//
// A page names it, or several with a + between them. What follows goes to the first line of the code block, and the block is
// written here:
//
//   <!-- snippet: quick-start-greeter title="Greeter.cs" -->
//   <!-- endsnippet -->
public partial class Build
{
    static readonly Regex s_regionStart = new(@"^\s*(?:<!--\s*)?#region\b\s*(?<name>.*?)\s*(?:-->)?\s*$");
    static readonly Regex s_regionEnd = new(@"^\s*(?:<!--\s*)?#endregion\b");

    // The examples have other regions too, such as "License".
    static readonly Regex s_sampleName = new("^[a-z0-9-]+$");

    static readonly Regex s_snippet = new(
        @"^(?<start><!-- snippet: (?<names>[a-z0-9+-]+)(?<meta> [^\n]*?)? -->)\n.*?^(?<end><!-- endsnippet -->)$",
        RegexOptions.Multiline | RegexOptions.Singleline);

    AbsolutePath DocsSamplesDirectory => TestsDirectory / "Spring" / "Spring.Documentation.Tests";

    // On a build server the pages must match already: the site is never published from pages that the repository doesn't have.
    Target DocsSnippets => _ => _
        .Description("Copies the tested samples into the documentation pages; on a build server, checks that they match")
        .Executes(() =>
        {
            var snippets = ReadSnippets();
            var changed = new List<string>();
            var used = new HashSet<string>();

            foreach (var page in (DocsContentDirectory / "docs" / "4.x").GlobFiles("**/*.md").Append(DocsContentDirectory / "index.md"))
            {
                var original = File.ReadAllText(page);
                var newLine = original.Contains("\r\n") ? "\r\n" : "\n";
                var text = original.ReplaceLineEndings("\n");

                var markers = Regex.Count(text, "<!-- snippet:");
                var matches = s_snippet.Matches(text);
                Assert.True(markers == matches.Count, $"{page} has a snippet marker that is misspelt or has no endsnippet.");

                text = s_snippet.Replace(text, match =>
                {
                    var parts = match.Groups["names"].Value.Split('+').Select(name =>
                    {
                        Assert.True(snippets.TryGetValue(name, out var snippet), $"{page} shows the sample '{name}', which does not exist.");
                        used.Add(name);
                        return snippet;
                    }).ToList();
                    var code = string.Join("\n\n", parts.Select(x => x.Code));
                    return $"{match.Groups["start"].Value}\n```{parts[0].Language}{match.Groups["meta"].Value}\n{code}\n```\n{match.Groups["end"].Value}";
                }).ReplaceLineEndings(newLine);

                if (text != original)
                {
                    changed.Add(RootDirectory.GetRelativePathTo(page));
                    if (!IsServerBuild)
                    {
                        File.WriteAllText(page, text);
                    }
                }
            }

            Assert.True(changed.Count == 0 || !IsServerBuild,
                "These pages don't show the samples as they are now. Run './build.cmd DocsSnippets' and commit the result: " + string.Join(", ", changed));
            Log.Information("{Changed} of the pages changed. {Used} of {Count} samples are shown", changed.Count, used.Count, snippets.Count);
        });

    Dictionary<string, (string Language, string Code)> ReadSnippets()
    {
        var snippets = new Dictionary<string, (string Language, string Code)>();
        // The build puts copies of App.config into obj and bin.
        var files = new[] { DocsSamplesDirectory, ExamplesDirectory }
            .SelectMany(directory => directory.GlobFiles("**/*.cs", "**/*.xml", "**/*.config"))
            .Where(file => !RootDirectory.GetRelativePathTo(file).ToString().Split('/', '\\').Any(x => x is "obj" or "bin"));
        foreach (var file in files)
        {
            var open = new Stack<(string Name, List<string> Lines)>();
            foreach (var line in File.ReadAllLines(file))
            {
                if (s_regionStart.Match(line) is { Success: true } start)
                {
                    open.Push((start.Groups["name"].Value, []));
                }
                else if (s_regionEnd.IsMatch(line))
                {
                    Assert.NotEmpty(open, $"{file} has an #endregion too many.");
                    var (name, lines) = open.Pop();
                    if (!s_sampleName.IsMatch(name))
                    {
                        continue;
                    }

                    var added = snippets.TryAdd(name, (file.Extension == ".cs" ? "csharp" : "xml", Unindent(lines)));
                    Assert.True(added, $"The sample '{name}' exists twice, the second time in {file}.");
                }
                else
                {
                    // A region inside another one is part of both.
                    foreach (var region in open)
                    {
                        region.Lines.Add(line);
                    }
                }
            }

            Assert.Empty(open, $"{file} has a #region without an #endregion.");
        }

        return snippets;
    }

    static string Unindent(List<string> lines)
    {
        var indent = lines.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Length - x.TrimStart().Length).DefaultIfEmpty().Min();
        return string.Join('\n', lines.Select(x => x.Length < indent ? "" : x[indent..].TrimEnd())).Trim('\n');
    }

    static readonly Regex s_snippetMarker = new(@"^<!-- (?:snippet: [^\n]*|endsnippet) -->\n", RegexOptions.Multiline);
    static readonly Regex s_markdownLink = new(@"\]\((?!https?:|mailto:|#)(?<target>[^)\s]+)");
    static readonly Regex s_apiAutoLink = new(@"\[\]\(api:(?<name>[^)\s]+)\)");

    // Douze writes a Markdown copy of each page, for AI tools. This removes the markers of the samples from it, and makes its
    // links lead to the copies of the other pages: Douze leaves them as they are in the source, relative to a source file that
    // the site doesn't have. The second part can go when Douze does that by itself.
    void FinishMarkdownCopies()
    {
        const string site = "https://springframework.net";
        var broken = new List<string>();

        foreach (var copy in (DocsSiteDirectory / "docs").GlobFiles("**/index.html.md"))
        {
            var folder = DocsSiteDirectory.GetRelativePathTo(copy.Parent).ToString().Replace('\\', '/');
            // /docs/4.x/start/ is docs/4.x/start.md or docs/4.x/start/index.md, and links are relative to that file.
            var source = (DocsContentDirectory / folder / "index.md").FileExists() ? $"/{folder}/" : $"/{folder[..folder.LastIndexOf('/')]}/";
            var version = folder.Split('/')[1];

            var text = s_apiAutoLink.Replace(s_snippetMarker.Replace(File.ReadAllText(copy), ""), match => $"[`{match.Groups["name"].Value}`](api:{match.Groups["name"].Value})");
            text = s_markdownLink.Replace(text, match =>
            {
                var link = match.Groups["target"].Value;
                if (link.StartsWith("api:", StringComparison.Ordinal))
                {
                    link = $"/docs/{version}/api/{link["api:".Length..].ToLowerInvariant()}/";
                }

                var address = new Uri(new Uri(site + source), link);
                var path = address.AbsolutePath;
                if (path.EndsWith(".md", StringComparison.Ordinal))
                {
                    path = Regex.Replace(path[..^".md".Length], "/index$", "") + "/index.html.md";
                }
                else if (path.EndsWith('/') && (DocsSiteDirectory / $"{path[1..]}index.html.md").FileExists())
                {
                    path += "index.html.md";
                }

                var file = DocsSiteDirectory / Uri.UnescapeDataString(path[1..] + (path.EndsWith('/') ? "index.html" : ""));
                if (!file.FileExists())
                {
                    broken.Add($"{folder}: {match.Groups["target"].Value}");
                }

                return $"]({site}{path}{address.Fragment}";
            });
            File.WriteAllText(copy, text);
        }

        Assert.Empty(broken, "Links in Markdown copies lead nowhere:" + Environment.NewLine + string.Join(Environment.NewLine, broken));
    }
}
