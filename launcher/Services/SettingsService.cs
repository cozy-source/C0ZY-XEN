using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public sealed class ProfileDefinition
    {
        public string Key { get; set; }
        public string DisplayName { get; set; }
        public string Summary { get; set; }
    }

    public static class SettingsService
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static readonly ProfileDefinition[] CompatibilityProfiles =
        {
            new ProfileDefinition
            {
                Key = "reference",
                DisplayName = "Reference — C0ZY-XEN (6 Workers / Submit 1 / 4 Pipeline)",
                Summary = "Preserved C0ZY-XEN Wave 13 reference configuration on tested hardware (16 GB VRAM / 32 GB RAM). Six translation workers, one submission frame ahead, four pipeline workers, and all preserved runtime parameters."
            },
            new ProfileDefinition
            {
                Key = "safe_mode",
                DisplayName = "Upstream Safe Mode — Proposed Reduced Budget (Unvalidated)",
                Summary = "Proposed upstream reduced-budget profile (65% texture room, 2048 MB targets, 768 MB card buffers, 2 pipeline workers, VSync ON, FG OFF). Unvalidated for C0ZY-XEN; below 12 GB VRAM is outside current development scope."
            },
            new ProfileDefinition
            {
                Key = "low_commit",
                DisplayName = "Low-Commit NVMe — Proposed File-Backed Pages",
                Summary = "Reference settings with VICTORY_FILE_PHYSICAL=1 for NVMe-backed physical pages."
            },
            new ProfileDefinition
            {
                Key = "native_no_fg",
                DisplayName = "Native Rendering — Frame Generation Off",
                Summary = "Reference settings with FidelityFX Frame Generation disabled (native frame pacing without frame-generation interpolation)."
            },
            new ProfileDefinition
            {
                Key = "balanced_upstream",
                DisplayName = "Upstream Wave 13 Balanced (4 Workers / Submit 2)",
                Summary = "Original upstream Wave 13 balanced baseline (four translation workers, two submission frames ahead, four pipeline workers)."
            }
        };

        public static string GetSettingsFilePath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "C0ZY-XEN-Launcher", "settings.json");
        }

        public static LauncherSettings CreateReferenceDefaults(string runtimeDir, string targetAppExe)
        {
            return new LauncherSettings
            {
                RuntimeDir = runtimeDir ?? string.Empty,
                TargetAppExe = targetAppExe ?? string.Empty,
                ConsoleModel = "series-s",
                CompatibilityProfile = "reference",
                ExitAfterLaunch = true,
                ThinThreads = 6,
                SubmitFrames = 1,
                PipelineWorkers = 4,
                FrameGenEnabled = true,
                FrameGenHudless = true,
                FrameGenAhead = true,
                AllowTearing = true,
                VSync = false,
                OutputResolution = string.Empty,
                WindowMode = "windowed",
                JoinParts = 16,
                HelperPriority = true,
                PortDescriptors = true,
                FilePhysical = "auto",
                OverlayEnabled = true,
                OverlayCorner = "top-right",
                SkipIntro = true,
                RecordFrameTimesCsv = true,
                Phase2Profile = false,
                HeapRecheck = true,
                PipelineWaitMs = string.Empty,
                LaneCore = false,
                ExperimentalCbv = false
            };
        }

        public static LauncherSettings LoadOrDefault(string defaultRuntimeDir)
        {
            string path = GetSettingsFilePath();
            if (File.Exists(path))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    var ser = new DataContractJsonSerializer(typeof(LauncherSettings));
                    using (var ms = new MemoryStream(bytes))
                    {
                        var loaded = ser.ReadObject(ms) as LauncherSettings;
                        if (loaded != null)
                        {
                            if (string.IsNullOrWhiteSpace(loaded.RuntimeDir))
                                loaded.RuntimeDir = defaultRuntimeDir ?? string.Empty;
                            return loaded;
                        }
                    }
                }
                catch
                {
                    // Fall back to safe reference defaults
                }
            }

            return CreateReferenceDefaults(defaultRuntimeDir, string.Empty);
        }

        public static void Save(LauncherSettings settings)
        {
            string path = GetSettingsFilePath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var ser = new DataContractJsonSerializer(typeof(LauncherSettings));
            using (var ms = new MemoryStream())
            {
                ser.WriteObject(ms, settings);
                string json = Encoding.UTF8.GetString(ms.ToArray());
                File.WriteAllText(path, json, Utf8NoBom);
            }
        }

        public static void ApplyCompatibilityProfile(LauncherSettings settings, string profileKey)
        {
            string savedRuntime = settings.RuntimeDir;
            string savedTarget = settings.TargetAppExe;
            string savedConsole = settings.ConsoleModel;
            bool savedExit = settings.ExitAfterLaunch;
            string savedResolution = settings.OutputResolution;
            string savedWindowMode = settings.WindowMode;

            var baseline = CreateReferenceDefaults(savedRuntime, savedTarget);
            baseline.ConsoleModel = savedConsole;
            baseline.ExitAfterLaunch = savedExit;
            baseline.OutputResolution = savedResolution;
            baseline.WindowMode = savedWindowMode;
            baseline.CompatibilityProfile = profileKey ?? "reference";

            switch ((profileKey ?? "reference").ToLowerInvariant())
            {
                case "safe_mode":
                    baseline.ThinThreads = 4;
                    baseline.SubmitFrames = 1;
                    baseline.PipelineWorkers = 2;
                    baseline.JoinParts = 12;
                    baseline.HelperPriority = false;
                    baseline.PortDescriptors = false;
                    baseline.FilePhysical = "1";
                    baseline.FrameGenEnabled = false;
                    baseline.VSync = true;
                    baseline.AllowTearing = false;
                    break;
                case "low_commit":
                    baseline.FilePhysical = "1";
                    break;
                case "native_no_fg":
                    baseline.FrameGenEnabled = false;
                    break;
                case "balanced_upstream":
                    baseline.ThinThreads = 4;
                    baseline.SubmitFrames = 2;
                    baseline.PipelineWorkers = 4;
                    break;
                case "reference":
                default:
                    baseline.CompatibilityProfile = "reference";
                    break;
            }

            // Copy values back onto target instance
            settings.CompatibilityProfile = baseline.CompatibilityProfile;
            settings.ThinThreads = baseline.ThinThreads;
            settings.SubmitFrames = baseline.SubmitFrames;
            settings.PipelineWorkers = baseline.PipelineWorkers;
            settings.FrameGenEnabled = baseline.FrameGenEnabled;
            settings.FrameGenHudless = baseline.FrameGenHudless;
            settings.FrameGenAhead = baseline.FrameGenAhead;
            settings.AllowTearing = baseline.AllowTearing;
            settings.VSync = baseline.VSync;
            settings.JoinParts = baseline.JoinParts;
            settings.HelperPriority = baseline.HelperPriority;
            settings.PortDescriptors = baseline.PortDescriptors;
            settings.FilePhysical = baseline.FilePhysical;
            settings.OverlayEnabled = baseline.OverlayEnabled;
            settings.OverlayCorner = baseline.OverlayCorner;
            settings.SkipIntro = baseline.SkipIntro;
            settings.RecordFrameTimesCsv = baseline.RecordFrameTimesCsv;
            settings.Phase2Profile = baseline.Phase2Profile;
            settings.HeapRecheck = baseline.HeapRecheck;
            settings.PipelineWaitMs = baseline.PipelineWaitMs;
            settings.LaneCore = baseline.LaneCore;
            settings.ExperimentalCbv = baseline.ExperimentalCbv;
        }

        public static ValidationSummary Validate(LauncherSettings settings, RuntimeInfo runtime, bool requireTargetApp)
        {
            var summary = new ValidationSummary();
            if (settings == null)
            {
                summary.Errors.Add("Settings object is null.");
                return summary;
            }

            if (runtime == null || !runtime.IsValidRuntimeFolder)
            {
                string missing = runtime != null && runtime.MissingComponents.Count > 0
                    ? string.Join(", ", runtime.MissingComponents)
                    : "Runtime folder is invalid";
                summary.Errors.Add("Runtime installation incomplete: " + missing + ".");
            }

            if (requireTargetApp || !string.IsNullOrWhiteSpace(settings.TargetAppExe))
            {
                ValidateTargetExecutable(settings.TargetAppExe, settings.RuntimeDir, summary);
            }

            if (settings.ThinThreads < 1 || settings.ThinThreads > 32)
                summary.Errors.Add("Translation workers (VICTORY_THIN_THREADS) must be between 1 and 32.");

            if (settings.SubmitFrames < 0 || settings.SubmitFrames > 2)
                summary.Errors.Add("Submission frames ahead (VICTORY_SUBMIT_FRAMES) must be 0, 1, or 2.");

            if (settings.PipelineWorkers < 1 || settings.PipelineWorkers > 64)
                summary.Errors.Add("Pipeline workers (VICTORY_PIPELINE_WORKERS) must be between 1 and 64.");

            if (settings.JoinParts < 1 || settings.JoinParts > 32)
                summary.Errors.Add("Joined list parts (VICTORY_JOIN_PARTS) must be between 1 and 32.");

            if (!string.Equals(settings.ConsoleModel, "series-s", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(settings.ConsoleModel, "series-x", StringComparison.OrdinalIgnoreCase))
            {
                summary.Errors.Add("Console profile must be series-s or series-x.");
            }

            if (!string.Equals(settings.FilePhysical, "auto", StringComparison.OrdinalIgnoreCase) &&
                settings.FilePhysical != "0" && settings.FilePhysical != "1")
            {
                summary.Errors.Add("File-backed physical memory (VICTORY_FILE_PHYSICAL) must be auto, 0, or 1.");
            }

            string[] validCorners = { "top-right", "top-left", "bottom-right", "bottom-left" };
            if (Array.IndexOf(validCorners, (settings.OverlayCorner ?? string.Empty).ToLowerInvariant()) < 0)
                summary.Errors.Add("Overlay corner must be top-right, top-left, bottom-right, or bottom-left.");

            if (!string.IsNullOrWhiteSpace(settings.OutputResolution))
            {
                int w, h;
                if (!TryParseResolution(settings.OutputResolution, out w, out h))
                {
                    summary.Errors.Add("Output resolution (VICTORY_DISPLAY_MODE) must be blank or WxH within 640x360 to 7680x4320.");
                }
            }

            string[] validWindowModes = { "windowed", "borderless", "fullscreen" };
            if (Array.IndexOf(validWindowModes, (settings.WindowMode ?? "windowed").ToLowerInvariant()) < 0)
                summary.Errors.Add("Window mode must be windowed, borderless, or fullscreen.");

            if (!string.IsNullOrWhiteSpace(settings.PipelineWaitMs))
            {
                int waitMs;
                if (!int.TryParse(settings.PipelineWaitMs.Trim(), out waitMs) || waitMs < 1 || waitMs > 5000)
                    summary.Errors.Add("Pipeline wait budget (VICTORY_PIPELINE_WAIT_MS) must be blank or an integer from 1 to 5000 ms.");
            }

            if (settings.FrameGenEnabled && runtime != null && runtime.RuntimeExeExists && !runtime.FidelityFxFrameGenSupported)
            {
                summary.Warnings.Add("FidelityFX Frame Generation DLLs are not present in the selected runtime folder; Frame Generation will be disabled at launch.");
            }

            if (settings.VSync && settings.AllowTearing)
            {
                summary.Warnings.Add("Allow Tearing has no effect while VSync is enabled.");
            }

            return summary;
        }

        private static void ValidateTargetExecutable(string exePath, string runtimeDir, ValidationSummary summary)
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                summary.Errors.Add("Select an authorized test application executable before launching.");
                return;
            }

            string cleaned = exePath.Trim().Trim('"');
            string full;
            try
            {
                full = Path.GetFullPath(cleaned);
            }
            catch
            {
                summary.Errors.Add("Target application path is invalid.");
                return;
            }

            string fileName = Path.GetFileName(full);
            if (string.Equals(fileName, "RAZDA4A_XEN.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fileName, "victory.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fileName, "C0ZY-XEN-Launcher.exe", StringComparison.OrdinalIgnoreCase))
            {
                summary.Errors.Add("Target application cannot be the runtime or launcher executable.");
                return;
            }

            if (!File.Exists(full))
            {
                summary.Errors.Add("Target application executable does not exist on disk.");
                return;
            }

            string appDir = Path.GetDirectoryName(full) ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(runtimeDir))
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(appDir).TrimEnd('\\'), Path.GetFullPath(runtimeDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    {
                        summary.Errors.Add("Target application must reside in its own unpacked folder, not inside the runtime directory.");
                        return;
                    }
                }
                catch { }
            }

            if (!File.Exists(Path.Combine(appDir, "MicrosoftGame.config")))
            {
                summary.Errors.Add("Authorized test application validation failed: MicrosoftGame.config was not found next to the target executable.");
            }
        }

        public static bool TryParseResolution(string value, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(value)) return false;

            var m = Regex.Match(value.Trim(), @"^(\d{3,4})\s*[xX]\s*(\d{3,4})$");
            if (!m.Success) return false;

            if (!int.TryParse(m.Groups[1].Value, out width) || !int.TryParse(m.Groups[2].Value, out height))
                return false;

            return width >= 640 && width <= 7680 && height >= 360 && height <= 4320;
        }

        public static Dictionary<string, string> BuildRuntimeEnvironment(LauncherSettings settings, RuntimeInfo runtime)
        {
            string root = Path.GetFullPath(settings.RuntimeDir.Trim());
            string gameDir = Path.GetDirectoryName(Path.GetFullPath(settings.TargetAppExe.Trim().Trim('"'))) ?? string.Empty;

            bool effectiveFg = settings.FrameGenEnabled && (runtime == null || runtime.FidelityFxFrameGenSupported);

            // Exact reference environment matching C0ZY-SixThreads-Submit1.bat
            var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["VICTORY_ALLOW_TEARING"] = settings.AllowTearing ? "1" : "0",
                ["VICTORY_AMBIENT"] = "0.75",
                ["VICTORY_AMBIENT_AIR"] = "1.5",
                ["VICTORY_AMBIENT_REFLECT"] = "1.0",
                ["VICTORY_BURY_LAG"] = "4",
                ["VICTORY_CACHE_DIR"] = Path.Combine(root, "cache"),
                ["VICTORY_CARD_AWAKE"] = "1",
                ["VICTORY_CARD_REHASH_RUNS"] = "1",
                ["VICTORY_CARD_STEPS"] = "2",
                ["VICTORY_CLOSED_PLAN"] = "1",
                ["VICTORY_COMPUTE_LATE_WAIT_MS"] = "400",
                ["VICTORY_COMPUTE_WAIT_MS"] = "5000",
                ["VICTORY_DATA_DIR"] = Path.Combine(root, "data"),
                ["VICTORY_FETCH_CHECK"] = "1",
                ["VICTORY_FIDELITYFX_DIR"] = Path.Combine(root, "fidelityfx"),
                ["VICTORY_FIDELITYFX_FRAMEGEN"] = effectiveFg ? "1" : "0",
                ["VICTORY_FILE_CACHE"] = "1",
                ["VICTORY_FILE_PHYSICAL"] = settings.FilePhysical,
                ["VICTORY_FRAMEGEN_AHEAD"] = settings.FrameGenAhead ? "1" : "0",
                ["VICTORY_FRAMEGEN_HUDLESS"] = settings.FrameGenHudless ? "1" : "0",
                ["VICTORY_FRAME_INTERVAL_MS"] = "16.667",
                ["VICTORY_FSR_PC"] = "1",
                ["VICTORY_GAME_DIR"] = gameDir,
                ["VICTORY_HELPER_PRIORITY"] = settings.HelperPriority ? "1" : "0",
                ["VICTORY_HOLES_ONCE"] = "30",
                ["VICTORY_INDIRECT_BATCH"] = "1",
                ["VICTORY_INDIRECT_WINDOW"] = "0",
                ["VICTORY_JOIN_BARRIERS"] = "1",
                ["VICTORY_JOIN_COPIES"] = "1",
                ["VICTORY_JOIN_PARTS"] = settings.JoinParts.ToString(),
                ["VICTORY_KBM_PC"] = "1",
                ["VICTORY_KEEP_FREED"] = "0",
                ["VICTORY_KEEP_SHOWN"] = "2",
                ["VICTORY_LAND_SKIP"] = "1",
                ["VICTORY_LAND_THREADS"] = "3",
                ["VICTORY_LATE_WAIT_LISTS"] = "160",
                ["VICTORY_LIBRARY"] = "1",
                ["VICTORY_LIBRARY_SAVE_S"] = "60",
                ["VICTORY_LIBRARY_STORE_LATER"] = "1",
                ["VICTORY_LIST_IDLE_MOST"] = "1024",
                ["VICTORY_LIST_IDLE_TRIM_S"] = "60",
                ["VICTORY_LOG"] = "info",
                ["VICTORY_LOG_FILE"] = Path.Combine(root, "logs", "c0zy_launcher_run.log"),
                ["VICTORY_MAP_THREADS"] = "1",
                ["VICTORY_MEMORY_MAP"] = "0",
                ["VICTORY_PANEL"] = settings.OverlayEnabled ? "1" : "0",
                ["VICTORY_PANEL_POS"] = settings.OverlayCorner,
                ["VICTORY_PIPELINE_BOOK"] = "1",
                ["VICTORY_PIPELINE_WORKERS"] = settings.PipelineWorkers.ToString(),
                ["VICTORY_PLACED_ORDER"] = "1",
                ["VICTORY_PORT_DESCRIPTORS"] = settings.PortDescriptors ? "1" : "0",
                ["VICTORY_PORT_GUARD"] = "1",
                ["VICTORY_PORT_JOURNAL"] = "1",
                ["VICTORY_READ_KEEP_MB"] = "16",
                ["VICTORY_RELAY"] = "2",
                ["VICTORY_RELAY_COPY"] = "1",
                ["VICTORY_RESIDENCY"] = "1",
                ["VICTORY_SCALAR_SPLITS"] = "0",
                ["VICTORY_SCRATCH_SPARE_MB"] = "16",
                ["VICTORY_SEGMENT_TIGHT"] = "92",
                ["VICTORY_SEND_BAR"] = "0",
                ["VICTORY_SHOW_AFTER"] = "1",
                ["VICTORY_SKIP_INTRO"] = settings.SkipIntro ? "1" : "0",
                ["VICTORY_SKIP_PIPELINES"] = "240cb516c1af0bc3",
                ["VICTORY_SNAPSHOT_POOL"] = "32",
                ["VICTORY_STAGING_BAR"] = "0",
                ["VICTORY_STAGING_IDLE_MS"] = "1500",
                ["VICTORY_SUBMIT_FRAMES"] = settings.SubmitFrames.ToString(),
                ["VICTORY_SWEEP_ASYNC"] = "1",
                ["VICTORY_TEXTURE_AWAY_MS"] = "10000",
                ["VICTORY_TEXTURE_LOOK_MS"] = "350",
                ["VICTORY_TEXTURE_NO_WAIT"] = "1",
                ["VICTORY_THIN"] = "1",
                ["VICTORY_THIN_THREADS"] = settings.ThinThreads.ToString(),
                ["VICTORY_UPLOAD_AHEAD"] = "1",
                ["VICTORY_UP_QUEUE"] = "1",
                ["VICTORY_VSYNC"] = settings.VSync ? "1" : "0",
                ["VICTORY_WAIT_RESIDENT"] = "textures",
                ["VICTORY_WC_NO_BACK"] = "1",
                ["VICTORY_WIDE_BACK"] = "1",
                ["VICTORY_WIDE_SPIN"] = "100",
                ["VICTORY_WINDOW_IDLE_MS"] = "2500",
                ["VICTORY_PHASE2_PROFILE"] = settings.Phase2Profile ? "1" : "0"
            };

            if (settings.RecordFrameTimesCsv)
            {
                env["VICTORY_FRAME_TIMES_FILE"] = Path.Combine(root, "logs", "c0zy_launcher_frames.csv");
            }

            if (string.Equals(settings.CompatibilityProfile, "safe_mode", StringComparison.OrdinalIgnoreCase))
            {
                env["VICTORY_SEGMENT_TIGHT"] = "85";
                env["VICTORY_TEXTURE_KEEP_PERCENT"] = "40";
                env["VICTORY_TEXTURE_ROOM_PERCENT"] = "65";
                env["VICTORY_TEXTURE_STAGE_MB"] = "64";
                env["VICTORY_STAGING_MAX_MB"] = "96";
                env["VICTORY_STAGING_IDLE_MS"] = "1000";
                env["VICTORY_WINDOW_BUDGET_MB"] = "96";
                env["VICTORY_WINDOW_IDLE_MS"] = "2000";
                env["VICTORY_SEND_SPARE_MB"] = "24";
                env["VICTORY_CARD_BUFFERS_MIN_KB"] = "128";
                env["VICTORY_CARD_BUFFERS_MB"] = "768";
                env["VICTORY_CARD_ROOM_FOR_TARGETS_MB"] = "2048";
                env["VICTORY_LIST_IDLE_MOST"] = "128";
                env["VICTORY_LIST_IDLE_TRIM_S"] = "30";
                env["VICTORY_LATE_WAIT_LISTS"] = "128";
                env["VICTORY_SNAPSHOT_POOL"] = "24";
            }

            if (!string.IsNullOrWhiteSpace(settings.OutputResolution))
            {
                int w, h;
                if (TryParseResolution(settings.OutputResolution, out w, out h))
                    env["VICTORY_DISPLAY_MODE"] = $"{w}x{h}";
            }

            if (string.Equals(settings.WindowMode, "borderless", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(settings.WindowMode, "fullscreen", StringComparison.OrdinalIgnoreCase))
            {
                env["VICTORY_WINDOW_MODE"] = settings.WindowMode.ToLowerInvariant();
            }

            if (!settings.HeapRecheck)
                env["VICTORY_HEAP_RECHECK"] = "0";

            if (!string.IsNullOrWhiteSpace(settings.PipelineWaitMs) && int.TryParse(settings.PipelineWaitMs.Trim(), out int pWait))
                env["VICTORY_PIPELINE_WAIT_MS"] = pWait.ToString();

            if (settings.LaneCore)
                env["VICTORY_LANE_CORE"] = "1";

            if (settings.ExperimentalCbv)
            {
                env["VICTORY_PORT_CBV"] = "1";
                env["VICTORY_PORT_CBV_PLACE"] = "1";
                env["VICTORY_PORT_CBV_SHADOW"] = "2";
            }

            return env;
        }
    }
}