using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Helpers
{
    /// <summary>
    /// Gathers Chromatics diagnostic files (console output, layer/palette/settings
    /// files, system info) into a zip the user can share with support. The zip
    /// is staged in a temp directory; callers are responsible for moving it to
    /// its final location and then calling <see cref="Cleanup"/> on the returned
    /// temp directory.
    /// </summary>
    public static class LogCollectionHelper
    {
        public sealed class CollectionResult
        {
            public string ZipPath { get; init; } = string.Empty;
            public string TempDirectory { get; init; } = string.Empty;
        }

        public static async Task<CollectionResult> CollectAsync(IEnumerable<string> consoleLines)
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "chromatics-logs-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempDir);

            try
            {
                var stagingDir = Path.Combine(tempDir, "staging");
                Directory.CreateDirectory(stagingDir);

                var redactor = CreateRedactor();

                await File.WriteAllTextAsync(
                    Path.Combine(stagingDir, "console.log"),
                    redactor.Redact(string.Join(Environment.NewLine, consoleLines ?? Array.Empty<string>())),
                    Encoding.UTF8);

                await File.WriteAllTextAsync(
                    Path.Combine(stagingDir, "system-info.txt"),
                    redactor.Redact(BuildSystemInfo()),
                    Encoding.UTF8);

                CopyConfigFiles(stagingDir, redactor);

                var zipPath = Path.Combine(tempDir, $"chromatics-logs-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
                ZipFile.CreateFromDirectory(stagingDir, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);

                Directory.Delete(stagingDir, recursive: true);

                return new CollectionResult { ZipPath = zipPath, TempDirectory = tempDir };
            }
            catch
            {
                Cleanup(tempDir);
                throw;
            }
        }

        public static void Cleanup(string tempDirectory)
        {
            if (string.IsNullOrEmpty(tempDirectory) || !Directory.Exists(tempDirectory)) return;
            try { Directory.Delete(tempDirectory, recursive: true); } catch { }
        }

        private static string BuildSystemInfo()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Chromatics diagnostic bundle ===");
            sb.AppendLine($"Captured: {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}");

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            sb.AppendLine($"Chromatics: {version}");
            sb.AppendLine($"OS: {Environment.OSVersion}");
            sb.AppendLine($"Runtime: {Environment.Version} ({System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription})");
            sb.AppendLine($"Architecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
            sb.AppendLine();
            sb.AppendLine($"BaseDirectory: {AppContext.BaseDirectory}");
            sb.AppendLine($"ConfigDirectory: {FileOperationsHelper.GetConfigDirectory()}");
            sb.AppendLine($"InstallKind: {(IsInstalledBuild() ? "Installer (Velopack)" : "Portable")}");
            return sb.ToString();
        }

        private static IEnumerable<string> ConfigFiles(string configDir, string name) =>
            Directory.EnumerateFiles(configDir, name + ".chromatics3")
                .Concat(Directory.EnumerateFiles(configDir, name + ".chromatics4"));

        private static LogRedactor CreateRedactor()
        {
            var settings = new List<string>();
            var folder = FileOperationsHelper.GetConfigDirectory();
            foreach (var path in ConfigFiles(folder, "settings*").Concat(ConfigFiles(folder, "devices*")))
            {
                try { settings.Add(ReadShared(path)); } catch { }
            }
            return new LogRedactor(settings, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }

        // The logger can hold verbose.log open while the zip is built.
        private static string ReadShared(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        private static void CopyRedacted(string source, string destination, LogRedactor redactor)
        {
            try { File.WriteAllText(destination, redactor.Redact(ReadShared(source)), Encoding.UTF8); } catch { }
        }

        private static void CopyConfigFiles(string destination, LogRedactor redactor)
        {
            var configDir = FileOperationsHelper.GetConfigDirectory();
            if (!Directory.Exists(configDir)) return;

            var configSubdir = Path.Combine(destination, "config");
            Directory.CreateDirectory(configSubdir);

            foreach (var src in ConfigFiles(configDir, "*"))
                CopyRedacted(src, Path.Combine(configSubdir, Path.GetFileName(src)), redactor);

            // Include the verbose log and its rotated predecessor if present.
            foreach (var logName in new[] { "verbose.log", "verbose.log.old" })
            {
                var src = Path.Combine(configDir, logName);
                if (!File.Exists(src)) continue;
                CopyRedacted(src, Path.Combine(destination, logName), redactor);
            }
        }

        private static bool IsInstalledBuild()
        {
            var exeDir = AppContext.BaseDirectory;
            var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return exeDir.StartsWith(Path.Combine(localApp, "Chromatics"), StringComparison.OrdinalIgnoreCase);
        }
    }
}
