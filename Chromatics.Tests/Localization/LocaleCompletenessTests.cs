using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Chromatics.Tests.Localization;

public class LocaleCompletenessTests
{
    public static IEnumerable<object[]> NonEnglishLocales => new[]
    {
        new object[] { "de" },
        new object[] { "es" },
        new object[] { "fr" },
        new object[] { "ja" },
        new object[] { "ko" },
        new object[] { "zh_CN" },
    };

    [Theory]
    [MemberData(nameof(NonEnglishLocales))]
    public void LocaleFile_ContainsAllEnglishKeys(string locale)
    {
        var localeDir = GetLocaleDirectory();
        var enPath = Path.Combine(localeDir, "en.json");
        var targetPath = Path.Combine(localeDir, $"{locale}.json");

        Assert.True(File.Exists(enPath), $"Master en.json not found at {enPath}");
        Assert.True(File.Exists(targetPath), $"{locale}.json not found at {targetPath}");

        var enKeys = LoadKeys(enPath);
        var targetKeys = LoadKeys(targetPath);

        var missing = enKeys.Except(targetKeys).OrderBy(k => k).ToList();

        Assert.True(missing.Count == 0,
            $"{locale}.json is missing {missing.Count} key(s) from en.json. " +
            $"Run `python translate.py --update` from the repo root to regenerate.\n" +
            "First missing keys:\n  " +
            string.Join("\n  ", missing.Take(10)) +
            (missing.Count > 10 ? $"\n  ...and {missing.Count - 10} more" : ""));
    }

    [Theory]
    [MemberData(nameof(NonEnglishLocales))]
    public void LocaleFile_HasNoOldKeysAndKeepsThePlaceholders(string locale)
    {
        var english = LoadKeys(Path.Combine(GetLocaleDirectory(), "en.json"));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(GetLocaleDirectory(), $"{locale}.json")));
        var entries = doc.RootElement.EnumerateObject().ToList();

        Assert.Empty(entries.Select(e => e.Name).Except(english));
        Assert.Empty(entries.GroupBy(e => e.Name).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.All(entries, e => Assert.Equal(Placeholders(e.Name), Placeholders(e.Value.GetString()!)));

        static string[] Placeholders(string text) => [.. Regex.Matches(text, @"\{\d").Select(m => m.Value).Order()];
    }

    [Fact]
    public void EnglishFile_HasEveryKeyOnceWithItselfAsTheText()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(GetLocaleDirectory(), "en.json")));
        var entries = doc.RootElement.EnumerateObject().ToList();

        Assert.Empty(entries.GroupBy(e => e.Name).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.All(entries, e => Assert.Equal(e.Name, e.Value.GetString()));
    }

    // A key that is missing from en.json shows in English in every language, and nothing else says so.
    [Fact]
    public void EnglishFile_HasEveryTextTheAppAsksFor()
    {
        var english = LoadKeys(Path.Combine(GetLocaleDirectory(), "en.json"));
        var app = Path.GetDirectoryName(GetLocaleDirectory())!;
        var asked = new SortedSet<string>();

        foreach (var file in Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories).Where(IsSource))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\{loc:Tr Key=(?:'([^']*)'|([^'}]+))\}"))
                asked.Add(System.Net.WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim('"'));

        foreach (var file in Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories).Where(IsSource))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), """\b(?:Instance|loc)\["((?:[^"\\]|\\.)*)"\]"""))
                asked.Add(Regex.Unescape(m.Groups[1].Value));

        // The import windows show these as they are returned.
        var files = File.ReadAllText(Path.Combine(app, "Helpers", "FileOperationsHelper.cs"));
        var reasons = Regex.Matches(files, """return \(false,\s*"([^"]+)"\)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(Regex.Count(files, @"return \(false,\s*[^n\s]"), reasons.Count);
        asked.UnionWith(reasons);

        Assert.True(asked.Count > 200, $"Only {asked.Count} texts were found, so the search is broken.");
        Assert.Empty(asked.Except(english));

        bool IsSource(string file) => Path.GetRelativePath(app, file).Split(Path.DirectorySeparatorChar)[0] is not ("bin" or "obj");
    }

    private static HashSet<string> LoadKeys(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return new HashSet<string>(doc.RootElement.EnumerateObject().Select(p => p.Name));
    }

    // [CallerFilePath] resolves at compile time to the absolute path of this
    // source file, which lets the test locate the locale/ directory in the
    // sibling project regardless of which build config the binary came from.
    private static string GetLocaleDirectory([CallerFilePath] string sourceFile = "")
    {
        var testDir = Path.GetDirectoryName(sourceFile)!;
        var testsRoot = Path.GetDirectoryName(testDir)!;
        var repoRoot = Path.GetDirectoryName(testsRoot)!;
        return Path.Combine(repoRoot, "Chromatics", "locale");
    }
}
