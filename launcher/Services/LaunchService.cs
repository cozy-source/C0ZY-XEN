using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class LaunchService
    {
        public static void LaunchRuntime(LauncherSettings settings, RuntimeInfo runtime)
        {
            var validation = SettingsService.Validate(settings, runtime, requireTargetApp: true);
            if (!validation.IsValid)
                throw new InvalidOperationException(string.Join("\n", validation.Errors));

            string root = Path.GetFullPath(settings.RuntimeDir.Trim());
            string exePath = Path.Combine(root, "RAZDA4A_XEN.exe");
            string targetExe = Path.GetFullPath(settings.TargetAppExe.Trim().Trim('"'));

            Directory.CreateDirectory(Path.Combine(root, "cache"));
            Directory.CreateDirectory(Path.Combine(root, "data"));
            Directory.CreateDirectory(Path.Combine(root, "logs"));

            var envMap = SettingsService.BuildRuntimeEnvironment(settings, runtime);

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = $"run --console {settings.ConsoleModel.ToLowerInvariant()} \"{targetExe}\" --execute",
                WorkingDirectory = root,
                UseShellExecute = false
            };

            // Clear inherited VICTORY_* variables before applying validated environment
            var toRemove = new List<string>();
            foreach (DictionaryEntry entry in psi.EnvironmentVariables)
            {
                var key = entry.Key as string;
                if (!string.IsNullOrEmpty(key) && key.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(key);
            }
            foreach (var key in toRemove)
                psi.EnvironmentVariables.Remove(key);

            foreach (var kv in envMap)
                psi.EnvironmentVariables[kv.Key] = kv.Value;

            Process.Start(psi);
        }
    }
}