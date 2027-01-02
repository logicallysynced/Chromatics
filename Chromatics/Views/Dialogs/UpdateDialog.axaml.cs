#nullable enable
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Chromatics.Helpers;
using Chromatics.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Views.Dialogs
{
    public partial class UpdateDialog : Window
    {
        private readonly UpdateResult _result = null!;
        private bool _installing;
        private readonly CancellationTokenSource _closed = new();

        public UpdateDialog() => InitializeComponent();

        public UpdateDialog(UpdateResult result)
        {
            InitializeComponent();
            _result = result;

            var current = typeof(UpdateDialog).Assembly.GetName().Version;
            var next = result.Info.TargetFullRelease.Version;
            VersionText.Text = string.Format(LocalizationService.Instance["Current: {0}   →   New: {1}"],
                $"{current?.Major}.{current?.Minor}.{current?.Build}", $"{next.Major}.{next.Minor}.{next.Patch}");

            if (result.IsPreRelease)
            {
                BetaBadge.IsVisible = true;
                BetaNote.IsVisible  = true;
            }

            ChangelogMarkdown.Markdown = BuildCumulativeChangelog(result);
        }

        // Concatenate notes from every release between the user's installed
        // version and the target - Velopack stores the changelog markdown on
        // each VelopackAsset at pack time, so DeltasToTarget gives us all
        // intermediate version notes. Showing only TargetFullRelease.Notes
        // would skip every release the user hasn't seen yet, which is the
        // common case for someone who skipped a few updates.
        private static string BuildCumulativeChangelog(UpdateResult result)
        {
            var versions = new List<(Velopack.SemanticVersion Version, string Notes)>();

            void AddIfNotes(Velopack.SemanticVersion? v, string? notes)
            {
                if (v == null || string.IsNullOrWhiteSpace(notes)) return;
                if (versions.Any(e => e.Version.Equals(v))) return;
                versions.Add((v, notes!));
            }

            AddIfNotes(result.Info.TargetFullRelease?.Version, result.Info.TargetFullRelease?.NotesMarkdown);

            if (result.Info.DeltasToTarget != null)
                foreach (var d in result.Info.DeltasToTarget)
                    AddIfNotes(d.Version, d.NotesMarkdown);

            if (versions.Count == 0)
                return LocalizationService.Instance["(No release notes provided.)"];

            // Newest first - same ordering as the CHANGELOG.md file the user
            // is used to seeing on GitHub.
            versions.Sort((a, b) => b.Version.CompareTo(a.Version));

            var sb = new StringBuilder();
            for (int i = 0; i < versions.Count; i++)
            {
                // TrimNotesToOwnSection keeps each entry to its own bullets:
                // notes from older publishes carry their own version heading
                // plus every older section, which doubled the version line
                // and repeated content across entries.
                var body = UpdateService.TrimNotesToOwnSection(
                    versions[i].Notes, versions[i].Version.ToString());
                if (string.IsNullOrWhiteSpace(body)) continue;

                if (sb.Length > 0) sb.AppendLine().AppendLine("---").AppendLine();
                sb.Append("## ").AppendLine(versions[i].Version.ToString());
                sb.AppendLine();
                sb.AppendLine(body);
            }
            return sb.Length > 0 ? sb.ToString() : LocalizationService.Instance["(No release notes provided.)"];
        }

        private async void OnInstall(object sender, RoutedEventArgs e)
        {
            if (_installing) return;
            _installing = true;
            var loc = LocalizationService.Instance;

            InstallButton.IsEnabled = false;
            LaterButton.IsEnabled   = false;
            DownloadProgress.IsVisible = true;
            StatusText.IsVisible = true;
            StatusText.Text = loc["Downloading…"];

            try
            {
                await UpdateService.DownloadAndPrepareAsync(_result, pct =>
                    Dispatcher.UIThread.Post(() => DownloadProgress.Value = pct), _closed.Token);
                App.Quit();
            }
            catch (OperationCanceledException) when (_closed.IsCancellationRequested) { }
            catch (Exception ex)
            {
                StatusText.Text = $"{loc["The update failed:"]} {ex.Message}";
                InstallButton.IsEnabled = true;
                LaterButton.IsEnabled   = true;
                DownloadProgress.IsVisible = false;
                _installing = false;
            }
        }

        private void OnLater(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosed(EventArgs e)
        {
            // Closing the window means the user changed their mind.
            _closed.Cancel();
            base.OnClosed(e);
        }
    }
}
