using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Chromatics.Tests.Docs;

// A guide that misses a file, or describes one that is gone, sends the next
// reader to the wrong place. These checks fail the build before that happens.
public class AgentGuideTests
{
    private const int MaxLines = 80;
    private static readonly string[] _projects = ["Chromatics", "Chromatics.Tests", "Chromatics.DecoratorHarnessUI", "Chromatics.RgbNet4"];
    private static readonly string[] _generatedFolders = ["bin", "obj"];

    public static TheoryData<string> CodeFolders()
    {
        var folders = new TheoryData<string>();
        foreach (var project in _projects)
            AddCodeFolders(Path.Combine(RepoRoot(), project), folders);
        return folders;
    }

    public static TheoryData<string> Guides()
    {
        var guides = new TheoryData<string> { "AGENTS.md" };
        foreach (var project in _projects)
            AddGuides(Path.Combine(RepoRoot(), project), guides);
        return guides;
    }

    [Theory]
    [MemberData(nameof(CodeFolders))]
    public void EveryCodeFolder_HasAGuideListingExactlyItsFiles(string folder)
    {
        var path = Path.Combine(RepoRoot(), folder);
        var guide = Path.Combine(path, "AGENTS.md");
        Assert.True(File.Exists(guide), $"{folder} has code but no AGENTS.md.");

        var expected = CodeFiles(path).Select(GuideName).ToHashSet();
        var listed = ListedFiles(File.ReadAllText(guide));

        Assert.True(expected.SetEquals(listed),
            $"{folder}/AGENTS.md is out of step. Not listed: [{string.Join(", ", expected.Except(listed))}]. " +
            $"Listed but missing: [{string.Join(", ", listed.Except(expected))}].");
    }

    [Theory]
    [MemberData(nameof(Guides))]
    public void Guide_IsShortAndItsLinksWork(string guide)
    {
        var path = Path.Combine(RepoRoot(), guide);
        var text = File.ReadAllText(path);

        Assert.InRange(File.ReadAllLines(path).Length, 1, MaxLines);

        foreach (Match link in Regex.Matches(text, @"\]\((?!https?:|#)([^)#]+)"))
        {
            var target = Path.Combine(Path.GetDirectoryName(path)!, link.Groups[1].Value);
            Assert.True(Path.Exists(target), $"{guide} links to {link.Groups[1].Value}, which does not exist.");
        }
    }

    // Only rows of the "## Files" section count, so prose elsewhere can name
    // files from other folders.
    private static HashSet<string> ListedFiles(string guide)
    {
        var section = Regex.Match(guide, @"^## Files\s*$(.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        return Regex.Matches(section.Groups[1].Value, @"^- `([^`]+)`", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
    }

    // A view and its code-behind share one row under the view's name.
    private static string GuideName(string file) =>
        file.EndsWith(".axaml.cs", StringComparison.Ordinal) ? file[..^3] : file;

    private static IEnumerable<string> CodeFiles(string folder) =>
        Directory.EnumerateFiles(folder)
            .Select(file => Path.GetFileName(file))
            .Where(name => name.EndsWith(".cs", StringComparison.Ordinal) || name.EndsWith(".axaml", StringComparison.Ordinal));

    private static void AddCodeFolders(string folder, TheoryData<string> folders)
    {
        if (CodeFiles(folder).Any())
            folders.Add(Relative(folder));
        foreach (var child in SourceSubfolders(folder))
            AddCodeFolders(child, folders);
    }

    private static void AddGuides(string folder, TheoryData<string> guides)
    {
        var guide = Path.Combine(folder, "AGENTS.md");
        if (File.Exists(guide))
            guides.Add(Relative(guide));
        foreach (var child in SourceSubfolders(folder))
            AddGuides(child, guides);
    }

    private static IEnumerable<string> SourceSubfolders(string folder) =>
        Directory.EnumerateDirectories(folder)
            .Where(child => !_generatedFolders.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase));

    private static string Relative(string path) =>
        Path.GetRelativePath(RepoRoot(), path).Replace('\\', '/');

    private static string RepoRoot([CallerFilePath] string sourceFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));
}
