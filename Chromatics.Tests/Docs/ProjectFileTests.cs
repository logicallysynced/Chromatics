using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Chromatics.Tests.Docs;

/// <summary>Things that have to match between the project files and the files next to them.</summary>
public class ProjectFileTests
{
    private static readonly string[] _projects = ["Chromatics", "Chromatics.Tests", "Chromatics.DecoratorHarnessUI"];

    [Fact]
    public void Changelog_StartsWithTheVersionOfTheApp()
    {
        var version = Regex.Match(Project("Chromatics"), @"<Version>(\d+\.\d+\.\d+)\.0</Version>").Groups[1].Value;
        var newest = Regex.Match(Read("CHANGELOG.md"), @"^## (\S+)", RegexOptions.Multiline).Groups[1].Value;

        Assert.NotEmpty(version);
        Assert.Equal(version, newest);
    }

    [Fact]
    public void SharedPackages_HaveTheSameVersionInEveryProject()
    {
        var different = _projects
            .SelectMany(project => Packages(Project(project)))
            .GroupBy(package => package.Name)
            .Where(versions => versions.Distinct().Count() > 1)
            .Select(versions => $"{versions.Key}: {string.Join(", ", versions.Select(v => v.Version).Distinct())}");

        Assert.Empty(different);
    }

    [Fact]
    public void RgbNetPackages_AllHaveOneExactVersion()
    {
        var versions = _projects
            .SelectMany(project => Packages(Project(project)))
            .Where(package => package.Name.StartsWith("RGB.NET.", StringComparison.Ordinal))
            .Select(package => package.Version)
            .Distinct();

        Assert.Matches(@"^\[[^,]+\]$", Assert.Single(versions));
    }

    [Fact]
    public void Notices_NameEveryPackageTheAppShips()
    {
        var notices = Read("THIRD-PARTY-NOTICES.md");
        var files = string.Join('\n', notices.Split('\n').Where(line => line.StartsWith("- Files: ", StringComparison.Ordinal)));
        var missing = Packages(Project("Chromatics"))
            .Select(package => package.Name)
            .Where(name => !Named(name, files));

        Assert.Empty(missing);
    }

    // "RGB.NET.Devices.*" stands for every package that starts that way.
    private static bool Named(string package, string files) =>
        Regex.Matches(files, @"[\w.]+\*?").Any(name => name.Value.EndsWith('*')
            ? package.StartsWith(name.Value[..^1], StringComparison.Ordinal)
            : name.Value == package);

    private static IEnumerable<(string Name, string Version)> Packages(string project) =>
        Regex.Matches(project, @"<PackageReference Include=""([^""]+)"" Version=""([^""]+)""")
            .Select(match => (match.Groups[1].Value, match.Groups[2].Value));

    private static string Project(string name) => Read(Path.Combine(name, $"{name}.csproj"));

    private static string Read(string path, [CallerFilePath] string sourceFile = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", path));
}
