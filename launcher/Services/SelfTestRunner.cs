using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class SelfTestRunner
    {
        public static int RunAll(string outputPath)
        {
            var sb = new StringBuilder();
            bool allPassed = true;

            void Check(string name, bool condition, string detail = "")
            {
                if (!condition) allPassed = false;
                sb.AppendLine($"[{(condition ? "PASS" : "FAIL")}] {name}{(string.IsNullOrEmpty(detail) ? "" : " — " + detail)}");
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "c0zy_xen_selftest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempRoot);

            try
            {
                // 1. Hardware detection (single-shot)
                var hw = HardwareDetector.DetectOnce();
                Check("Hardware detection CPU", !string.IsNullOrWhiteSpace(hw.CpuName) && hw.CpuThreads > 0, $"{hw.CpuName} ({hw.CpuThreads}T)");
                Check("Hardware detection Primary GPU", hw.PrimaryGpu != null && hw.PrimaryGpu.DedicatedVramBytes > 0, hw.PrimaryGpu != null ? $"{hw.PrimaryGpu.Name} ({hw.PrimaryGpu.DedicatedVramGb:0.0} GB)" : "None");
                Check("Hardware detection RAM", hw.InstalledRamBytes > 0, $"{hw.InstalledRamGb:0.0} GB");

                // 2. Relative runtime discovery & passive non-executing inspection
                string rtDir = RuntimeInspector.DiscoverDefaultRuntimeDir();
                var rt = RuntimeInspector.Inspect(rtDir);
                Check("Relative runtime discovery succeeds", !string.IsNullOrWhiteSpace(rtDir) && rt.IsValidRuntimeFolder, $"SHA256={rt.RuntimeSha256}");
                Check("Passive inspection does NOT execute runtime binary", !rt.VersionExecuted, rt.RuntimeVersion);

                bool refusedUntrusted = false;
                try
                {
                    RuntimeInspector.QueryRuntimeVersionTrusted(rt.RuntimeExePath, userExplicitlyTrusted: false);
                }
                catch (UnauthorizedAccessException)
                {
                    refusedUntrusted = true;
                }
                Check("Untrusted runtime execution is refused", refusedUntrusted);

                // Verify genuine bounded timeout without stdout/stderr deadlock
                bool timedOut;
                int exitCode;
                var swTimeout = Stopwatch.StartNew();
                RuntimeInspector.RunBoundedProcess(
                    "powershell.exe",
                    "-NoProfile -NonInteractive -Command \"Write-Output 'stream_line_1'; [Console]::Error.WriteLine('stream_err_1'); Start-Sleep -Milliseconds 3000\"",
                    350,
                    out timedOut,
                    out exitCode);
                swTimeout.Stop();
                Check("Bounded process timeout terminates without stream deadlock", timedOut && swTimeout.ElapsedMilliseconds >= 250 && swTimeout.ElapsedMilliseconds < 2200, $"Elapsed={swTimeout.ElapsedMilliseconds}ms");

                // 3. Reference defaults & decoupled CSV vs deep profiling
                var refSettings = SettingsService.CreateReferenceDefaults(rtDir, string.Empty);
                Check("Reference defaults have no hardcoded personal TargetAppExe", string.IsNullOrEmpty(refSettings.TargetAppExe));
                Check("Reference ThinThreads/SubmitFrames/PipelineWorkers == 6/1/4",
                    refSettings.ThinThreads == 6 && refSettings.SubmitFrames == 1 && refSettings.PipelineWorkers == 4);
                Check("CSV recording decoupled from Phase 2 deep profiling",
                    refSettings.RecordFrameTimesCsv && !refSettings.Phase2Profile);

                // Verify authorized test workload validation & unauthorized rejection
                string authDir = Path.Combine(tempRoot, "AuthorizedWorkload");
                string unauthDir = Path.Combine(tempRoot, "UnauthorizedWorkload");
                Directory.CreateDirectory(authDir);
                Directory.CreateDirectory(unauthDir);
                string authExe = Path.Combine(authDir, "test_workload.exe");
                string unauthExe = Path.Combine(unauthDir, "unauth_app.exe");
                File.WriteAllText(Path.Combine(authDir, "MicrosoftGame.config"), "<Game />", Encoding.UTF8);
                File.WriteAllBytes(authExe, new byte[] { 0x4D, 0x5A });
                File.WriteAllBytes(unauthExe, new byte[] { 0x4D, 0x5A });

                var authSettings = refSettings.Clone();
                authSettings.TargetAppExe = authExe;
                Check("Accepts authorized test workload with MicrosoftGame.config", SettingsService.Validate(authSettings, rt, requireTargetApp: true).IsValid);

                var unauthSettings = refSettings.Clone();
                unauthSettings.TargetAppExe = unauthExe;
                Check("Rejects unauthorized executable without MicrosoftGame.config", !SettingsService.Validate(unauthSettings, rt, requireTargetApp: true).IsValid);

                // 4. Exact comparison against C0ZY-SixThreads-Submit1.bat (missing, extra, differing, normalized paths)
                string refBatPath = Path.Combine(rtDir, "C0ZY-SixThreads-Submit1.bat");
                if (File.Exists(refBatPath))
                {
                    var expectedBat = ParseVictoryEnvFromBat(refBatPath);
                    var actualEnv = SettingsService.BuildRuntimeEnvironment(authSettings, rt);

                    string[] pathKeys =
                    {
                        "VICTORY_GAME_DIR",
                        "VICTORY_CACHE_DIR",
                        "VICTORY_DATA_DIR",
                        "VICTORY_FIDELITYFX_DIR",
                        "VICTORY_LOG_FILE",
                        "VICTORY_FRAME_TIMES_FILE"
                    };
                    var pathKeySet = new HashSet<string>(pathKeys, StringComparer.OrdinalIgnoreCase);

                    bool pathsNormalizedOk =
                        expectedBat.ContainsKey("VICTORY_GAME_DIR") &&
                        string.Equals(actualEnv["VICTORY_GAME_DIR"], authDir, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(actualEnv["VICTORY_CACHE_DIR"], Path.Combine(rtDir, "cache"), StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(actualEnv["VICTORY_DATA_DIR"], Path.Combine(rtDir, "data"), StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(actualEnv["VICTORY_FIDELITYFX_DIR"], Path.Combine(rtDir, "fidelityfx"), StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(actualEnv["VICTORY_LOG_FILE"], Path.Combine(rtDir, "logs", "c0zy_launcher_run.log"), StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(actualEnv["VICTORY_FRAME_TIMES_FILE"], Path.Combine(rtDir, "logs", "c0zy_launcher_frames.csv"), StringComparison.OrdinalIgnoreCase);
                    Check("Installation-specific environment paths normalized accurately", pathsNormalizedOk);

                    var missing = new List<string>();
                    var extra = new List<string>();
                    var differing = new List<string>();

                    foreach (var kv in expectedBat)
                    {
                        if (pathKeySet.Contains(kv.Key)) continue;
                        string actualVal;
                        if (!actualEnv.TryGetValue(kv.Key, out actualVal))
                            missing.Add(kv.Key);
                        else if (!string.Equals(actualVal, kv.Value, StringComparison.Ordinal))
                            differing.Add($"{kv.Key}(exp={kv.Value},act={actualVal})");
                    }
                    foreach (var kv in actualEnv)
                    {
                        if (pathKeySet.Contains(kv.Key)) continue;
                        if (!expectedBat.ContainsKey(kv.Key))
                            extra.Add(kv.Key);
                    }

                    Check("Exact reference environment parity (0 missing, 0 extra, 0 differing)",
                        missing.Count == 0 && extra.Count == 0 && differing.Count == 0,
                        $"TotalNonPath={expectedBat.Count - pathKeySet.Count} Missing={missing.Count} Extra={extra.Count} Differing={differing.Count}");

                    // Also verify RecordFrameTimesCsv=false omits VICTORY_FRAME_TIMES_FILE while preserving VICTORY_PHASE2_PROFILE=0
                    var noCsv = authSettings.Clone();
                    noCsv.RecordFrameTimesCsv = false;
                    var noCsvEnv = SettingsService.BuildRuntimeEnvironment(noCsv, rt);
                    Check("Disabling lightweight CSV omits VICTORY_FRAME_TIMES_FILE",
                        !noCsvEnv.ContainsKey("VICTORY_FRAME_TIMES_FILE") && noCsvEnv["VICTORY_PHASE2_PROFILE"] == "0");
                }

                // 5. Validation rejection tests
                var invalidRes = refSettings.Clone();
                invalidRes.OutputResolution = "99999x99999";
                Check("Rejects invalid output resolution", !SettingsService.Validate(invalidRes, rt, requireTargetApp: false).IsValid);

                var invalidThreads = refSettings.Clone();
                invalidThreads.ThinThreads = 99;
                Check("Rejects invalid thin thread count", !SettingsService.Validate(invalidThreads, rt, requireTargetApp: false).IsValid);

                var validRes = refSettings.Clone();
                validRes.OutputResolution = "1920x1080";
                validRes.WindowMode = "borderless";
                Check("Accepts valid resolution & reference settings", SettingsService.Validate(validRes, rt, requireTargetApp: false).IsValid);

                // 6. Hardware classifications & misleading wording removal
                var tiers = HardwareDetector.BuildHardwareProfileTiers(hw);
                Check("Six hardware profile tiers distinguish tested vs proposed",
                    tiers.Count == 6 &&
                    tiers.FindAll(t => t.IsValidated).Count == 2 &&
                    tiers.FindAll(t => !t.IsValidated && t.IsInformationalOnly).Count == 4);

                bool noZeroLatencyClaim = true;
                foreach (var p in SettingsService.CompatibilityProfiles)
                {
                    if (p.DisplayName.IndexOf("Zero-Latency", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.Summary.IndexOf("Zero-Latency", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        noZeroLatencyClaim = false;
                    }
                }
                Check("Removed misleading Zero-Latency profile wording", noZeroLatencyClaim);

                // 7. Structured allowlisted diagnostics & optional raw log excerpt
                string defaultJson = DiagnosticsService.BuildSanitizedReport(hw, rt, authSettings, null, includeRawLogExcerpt: false);
                Check("Default diagnostics export is structured allowlisted JSON without raw log excerpt",
                    defaultJson.Contains("\"report_mode\": \"allowlisted_structured_only\"") &&
                    !defaultJson.Contains("\"optional_raw_log_excerpt\"") &&
                    !defaultJson.Contains(authDir) &&
                    !defaultJson.Contains(Environment.UserName));

                string sample = $@"User={Environment.UserName} Machine={Environment.MachineName} Path=C:\Users\alice\Desktop\SecretGame\app.exe IP=192.168.1.42 Email=dev@example.com";
                string sanitized = DiagnosticsService.SanitizeText(sample, @"C:\Users\alice\Desktop\SecretGame");
                Check("Sanitizer strips username, machine, paths, IP, email",
                    !sanitized.Contains(Environment.UserName) &&
                    !sanitized.Contains(Environment.MachineName) &&
                    !sanitized.Contains(@"C:\Users\alice") &&
                    !sanitized.Contains("192.168.1.42") &&
                    !sanitized.Contains("dev@example.com"));

                // 8. FrameStats invalid/non-finite/non-positive rejection + real CSV parity
                bool rejectsZeroDt = ExpectInvalidCsv(Path.Combine(tempRoot, "zero_dt.csv"), "elapsed_s,dt_ms,draws\n31.0,0.0,100\n");
                bool rejectsNegDt = ExpectInvalidCsv(Path.Combine(tempRoot, "neg_dt.csv"), "elapsed_s,dt_ms,draws\n31.0,-4.2,100\n");
                bool rejectsNanDt = ExpectInvalidCsv(Path.Combine(tempRoot, "nan_dt.csv"), "elapsed_s,dt_ms,draws\n31.0,NaN,100\n");
                bool rejectsInfDt = ExpectInvalidCsv(Path.Combine(tempRoot, "inf_dt.csv"), "elapsed_s,dt_ms,draws\n31.0,Infinity,100\n");
                Check("FrameStats rejects zero, negative, NaN, and Infinity frame durations",
                    rejectsZeroDt && rejectsNegDt && rejectsNanDt && rejectsInfDt);

                string csvPath = Path.Combine(rtDir, "logs", "six_threads_submit1_frames.csv");
                if (File.Exists(csvPath))
                {
                    var stats = FrameStatsService.Compute(csvPath, excludeWarmup: true);
                    Check("FrameStats parses six_threads_submit1_frames.csv",
                        stats.TotalRows > 0 && stats.RetainedRows > 0 && stats.MeanFps > 0 && stats.OnePercentLowFps > 0,
                        $"Retained={stats.RetainedRows}/{stats.TotalRows}, FPS={stats.MeanFps:0.00}, 1%Low={stats.OnePercentLowFps:0.00}");
                }
                string lightweightCsv = Path.Combine(rtDir, "logs", "lightweight_frames.csv");
                if (File.Exists(lightweightCsv))
                {
                    var lwStats = FrameStatsService.Compute(lightweightCsv, excludeWarmup: true);
                    Check("FrameStats matches lightweight_frames.csv handoff baseline",
                        lwStats.TotalRows == 13053 && lwStats.RetainedRows == 11397 && Math.Abs(lwStats.MeanFps - 18.62) < 0.05,
                        $"Retained={lwStats.RetainedRows}/{lwStats.TotalRows}, FPS={lwStats.MeanFps:0.00}, 1%Low={lwStats.OnePercentLowFps:0.00}");
                }
            }
            catch (Exception ex)
            {
                allPassed = false;
                sb.AppendLine("[FAIL] Unhandled exception: " + ex);
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }

            if (!string.IsNullOrWhiteSpace(outputPath))
            {
                File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
            }
            return allPassed ? 0 : 1;
        }

        private static bool ExpectInvalidCsv(string path, string content)
        {
            File.WriteAllText(path, content, new UTF8Encoding(false));
            try
            {
                FrameStatsService.Compute(path, excludeWarmup: false);
                return false;
            }
            catch (InvalidDataException)
            {
                return true;
            }
        }

        private static Dictionary<string, string> ParseVictoryEnvFromBat(string batPath)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in File.ReadAllLines(batPath, Encoding.UTF8))
            {
                var m = Regex.Match(raw, @"^\s*set\s+""(VICTORY_[^=]+)=([^""]*)""", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    dict[m.Groups[1].Value.Trim()] = m.Groups[2].Value;
                }
            }
            return dict;
        }
    }
}