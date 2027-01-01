using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Models;
using Microsoft.Win32;
using System;
using System.IO;

namespace Chromatics.Helpers
{
    /// <summary>
    /// Owns the registry entry that starts Chromatics when the user signs in.
    /// </summary>
    public static class WindowsStartup
    {
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Chromatics4";

        public static void Set(bool enabled)
        {
            try
            {
                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
                Set(runKey, enabled, Environment.ProcessPath);
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"Failed to update Windows startup registry: {ex.Message}", forwardToSentry: false);
            }
        }

        public static void Set(RegistryKey runKey, bool enabled, string exePath)
        {
            if (enabled)
                runKey.SetValue(ValueName, $"\"{exePath}\"");
            else
                runKey.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        /// <summary>
        /// Up to 4.5.1 the "start minimised" switch wrote the startup entry and
        /// the "start with Windows" switch did nothing. Runs once per settings
        /// file, so a user who later removes the entry by hand keeps that choice.
        /// </summary>
        public static void RepairSwitchesOnce(SettingsModel settings)
        {
            if (settings == null || settings.startupSwitchesRepaired) return;

            try
            {
                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
                RepairSwitches(settings, runKey, Environment.ProcessPath);
                AppSettings.SaveSettings(settings);
            }
            catch (Exception ex)
            {
                Logger.WriteConsole(LoggerTypes.Error, $"Failed to read Windows startup registry: {ex.Message}", forwardToSentry: false);
            }
        }

        public static void RepairSwitches(SettingsModel settings, RegistryKey runKey, string exePath)
        {
            var existing = runKey.GetValue(ValueName) as string;
            settings.winstart |= existing != null;
            if (settings.winstart)
                Set(runKey, true, InstalledPath(existing) ?? exePath);
            settings.startupSwitchesRepaired = true;
        }

        // Installed and portable copies share one settings folder and one
        // startup entry, so whichever runs first must not take the entry over.
        private static string InstalledPath(string entry)
        {
            var path = entry?.Trim().Trim('"');
            return File.Exists(path) ? path : null;
        }
    }
}
