using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class DiagnosticsService
    {
        [DataContract]
        private sealed class HardwareDto
        {
            [DataMember(Name = "os_caption", Order = 1)] public string OsCaption { get; set; }
            [DataMember(Name = "os_build", Order = 2)] public string OsBuild { get; set; }
            [DataMember(Name = "cpu_name", Order = 3)] public string CpuName { get; set; }
            [DataMember(Name = "cpu_cores", Order = 4)] public int CpuCores { get; set; }
            [DataMember(Name = "cpu_threads", Order = 5)] public int CpuThreads { get; set; }
            [DataMember(Name = "primary_gpu_name", Order = 6)] public string PrimaryGpuName { get; set; }
            [DataMember(Name = "primary_gpu_vram_gb", Order = 7)] public double PrimaryGpuVramGb { get; set; }
            [DataMember(Name = "primary_gpu_driver", Order = 8)] public string PrimaryGpuDriver { get; set; }
            [DataMember(Name = "system_ram_gb", Order = 9)] public double SystemRamGb { get; set; }
            [DataMember(Name = "free_commit_gb", Order = 10)] public double FreeCommitGb { get; set; }
        }

        [DataContract]
        private sealed class RuntimeDto
        {
            [DataMember(Name = "version_status", Order = 1)] public string VersionStatus { get; set; }
            [DataMember(Name = "wave_number", Order = 2)] public int? WaveNumber { get; set; }
            [DataMember(Name = "wave_channel", Order = 3)] public string WaveChannel { get; set; }
            [DataMember(Name = "wave_commit", Order = 4)] public string WaveCommit { get; set; }
            [DataMember(Name = "runtime_exe_sha256", Order = 5)] public string RuntimeExeSha256 { get; set; }
            [DataMember(Name = "agility_dll_sha256", Order = 6)] public string AgilityDllSha256 { get; set; }
            [DataMember(Name = "launcher_exe_sha256", Order = 7)] public string LauncherExeSha256 { get; set; }
            [DataMember(Name = "framegen_supported", Order = 8)] public bool FrameGenSupported { get; set; }
            [DataMember(Name = "sha256sums_match", Order = 9)] public bool? Sha256SumsMatch { get; set; }
        }

        [DataContract]
        private sealed class ConfigurationDto
        {
            [DataMember(Name = "compatibility_profile", Order = 1)] public string CompatibilityProfile { get; set; }
            [DataMember(Name = "console_model", Order = 2)] public string ConsoleModel { get; set; }
            [DataMember(Name = "thin_threads", Order = 3)] public int ThinThreads { get; set; }
            [DataMember(Name = "submit_frames", Order = 4)] public int SubmitFrames { get; set; }
            [DataMember(Name = "pipeline_workers", Order = 5)] public int PipelineWorkers { get; set; }
            [DataMember(Name = "framegen_enabled", Order = 6)] public bool FrameGenEnabled { get; set; }
            [DataMember(Name = "framegen_hudless", Order = 7)] public bool FrameGenHudless { get; set; }
            [DataMember(Name = "framegen_ahead", Order = 8)] public bool FrameGenAhead { get; set; }
            [DataMember(Name = "vsync", Order = 9)] public bool VSync { get; set; }
            [DataMember(Name = "allow_tearing", Order = 10)] public bool AllowTearing { get; set; }
            [DataMember(Name = "display_mode", Order = 11)] public string DisplayMode { get; set; }
            [DataMember(Name = "window_mode", Order = 12)] public string WindowMode { get; set; }
            [DataMember(Name = "file_physical", Order = 13)] public string FilePhysical { get; set; }
            [DataMember(Name = "join_parts", Order = 14)] public int JoinParts { get; set; }
            [DataMember(Name = "port_descriptors", Order = 15)] public bool PortDescriptors { get; set; }
            [DataMember(Name = "helper_priority", Order = 16)] public bool HelperPriority { get; set; }
            [DataMember(Name = "heap_recheck", Order = 17)] public bool HeapRecheck { get; set; }
            [DataMember(Name = "lane_core", Order = 18)] public bool LaneCore { get; set; }
            [DataMember(Name = "record_frame_times_csv", Order = 19)] public bool RecordFrameTimesCsv { get; set; }
            [DataMember(Name = "phase2_deep_profile", Order = 20)] public bool Phase2DeepProfile { get; set; }
        }

        [DataContract]
        private sealed class FrameStatsDto
        {
            [DataMember(Name = "csv_file_name", Order = 1)] public string CsvFileName { get; set; }
            [DataMember(Name = "exclude_warmup_30s", Order = 2)] public bool ExcludeWarmup { get; set; }
            [DataMember(Name = "total_rows", Order = 3)] public int TotalRows { get; set; }
            [DataMember(Name = "retained_rows", Order = 4)] public int RetainedRows { get; set; }
            [DataMember(Name = "duration_s", Order = 5)] public double DurationSeconds { get; set; }
            [DataMember(Name = "mean_fps", Order = 6)] public double MeanFps { get; set; }
            [DataMember(Name = "one_percent_low_fps", Order = 7)] public double OnePercentLowFps { get; set; }
            [DataMember(Name = "median_ms", Order = 8)] public double MedianMs { get; set; }
            [DataMember(Name = "p95_ms", Order = 9)] public double P95Ms { get; set; }
            [DataMember(Name = "p99_ms", Order = 10)] public double P99Ms { get; set; }
            [DataMember(Name = "worst_ms", Order = 11)] public double WorstMs { get; set; }
            [DataMember(Name = "hitch_count_over_100ms", Order = 12)] public int HitchCountOver100Ms { get; set; }
            [DataMember(Name = "hitches_per_minute", Order = 13)] public double HitchesPerMinute { get; set; }
            [DataMember(Name = "mean_draws_per_frame", Order = 14)] public double MeanDrawsPerFrame { get; set; }
        }

        [DataContract]
        private sealed class SanitizedLogExcerptDto
        {
            [DataMember(Name = "source_file_name", Order = 1)] public string SourceFileName { get; set; }
            [DataMember(Name = "reviewed_before_export", Order = 2)] public bool ReviewedBeforeExport { get; set; }
            [DataMember(Name = "lines", Order = 3)] public List<string> Lines { get; set; }
        }

        [DataContract]
        private sealed class DiagnosticsReportDto
        {
            [DataMember(Name = "schema", Order = 1)] public string Schema { get; set; }
            [DataMember(Name = "generated_utc", Order = 2)] public string GeneratedUtc { get; set; }
            [DataMember(Name = "report_mode", Order = 3)] public string ReportMode { get; set; }
            [DataMember(Name = "hardware", Order = 4)] public HardwareDto Hardware { get; set; }
            [DataMember(Name = "runtime", Order = 5)] public RuntimeDto Runtime { get; set; }
            [DataMember(Name = "configuration", Order = 6)] public ConfigurationDto Configuration { get; set; }
            [DataMember(Name = "frame_statistics", Order = 7, EmitDefaultValue = false)] public FrameStatsDto FrameStatistics { get; set; }
            [DataMember(Name = "optional_raw_log_excerpt", Order = 8, EmitDefaultValue = false)] public SanitizedLogExcerptDto OptionalRawLogExcerpt { get; set; }
        }

        public static string BuildSanitizedReport(
            HardwareInfo hw,
            RuntimeInfo rt,
            LauncherSettings settings,
            FrameStatsResult stats,
            bool includeRawLogExcerpt = false)
        {
            var sensitive = CollectSensitivePaths(settings);
            Func<string, string> clean = s => SanitizeText(s ?? string.Empty, sensitive);

            string launcherExe = Assembly.GetExecutingAssembly().Location;
            string launcherSha = RuntimeInspector.ComputeSha256(launcherExe);

            var dto = new DiagnosticsReportDto
            {
                Schema = "c0zy-xen-diagnostics-v1",
                GeneratedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                ReportMode = includeRawLogExcerpt ? "allowlisted_plus_reviewed_log_excerpt" : "allowlisted_structured_only",
                Hardware = hw == null ? null : new HardwareDto
                {
                    OsCaption = clean(hw.OsCaption),
                    OsBuild = clean(hw.OsBuild),
                    CpuName = clean(hw.CpuName),
                    CpuCores = hw.CpuCores,
                    CpuThreads = hw.CpuThreads,
                    PrimaryGpuName = clean(hw.PrimaryGpu?.Name),
                    PrimaryGpuVramGb = hw.PrimaryGpu?.DedicatedVramGb ?? 0,
                    PrimaryGpuDriver = clean(hw.PrimaryGpu?.DriverVersion),
                    SystemRamGb = hw.InstalledRamGb,
                    FreeCommitGb = hw.FreeCommitGb
                },
                Runtime = rt == null ? null : new RuntimeDto
                {
                    VersionStatus = clean(rt.RuntimeVersion),
                    WaveNumber = rt.WaveJsonPresent ? rt.WaveNumber : null,
                    WaveChannel = rt.WaveJsonPresent ? clean(rt.WaveChannel) : string.Empty,
                    WaveCommit = rt.WaveJsonPresent ? clean(rt.WaveCommit) : string.Empty,
                    RuntimeExeSha256 = string.IsNullOrEmpty(rt.RuntimeSha256) ? string.Empty : rt.RuntimeSha256,
                    AgilityDllSha256 = string.IsNullOrEmpty(rt.AgilityDllSha256) ? string.Empty : rt.AgilityDllSha256,
                    LauncherExeSha256 = launcherSha ?? string.Empty,
                    FrameGenSupported = rt.FidelityFxFrameGenSupported,
                    Sha256SumsMatch = rt.MatchesSha256Sums
                },
                Configuration = settings == null ? null : new ConfigurationDto
                {
                    CompatibilityProfile = clean(settings.CompatibilityProfile),
                    ConsoleModel = clean(settings.ConsoleModel),
                    ThinThreads = settings.ThinThreads,
                    SubmitFrames = settings.SubmitFrames,
                    PipelineWorkers = settings.PipelineWorkers,
                    FrameGenEnabled = settings.FrameGenEnabled,
                    FrameGenHudless = settings.FrameGenHudless,
                    FrameGenAhead = settings.FrameGenAhead,
                    VSync = settings.VSync,
                    AllowTearing = settings.AllowTearing,
                    DisplayMode = string.IsNullOrWhiteSpace(settings.OutputResolution) ? "default" : clean(settings.OutputResolution),
                    WindowMode = clean(settings.WindowMode),
                    FilePhysical = clean(settings.FilePhysical),
                    JoinParts = settings.JoinParts,
                    PortDescriptors = settings.PortDescriptors,
                    HelperPriority = settings.HelperPriority,
                    HeapRecheck = settings.HeapRecheck,
                    LaneCore = settings.LaneCore,
                    RecordFrameTimesCsv = settings.RecordFrameTimesCsv,
                    Phase2DeepProfile = settings.Phase2Profile
                }
            };

            if (stats != null && stats.RetainedRows > 0)
            {
                dto.FrameStatistics = new FrameStatsDto
                {
                    CsvFileName = clean(Path.GetFileName(stats.FileName)),
                    ExcludeWarmup = stats.ExcludedWarmup,
                    TotalRows = stats.TotalRows,
                    RetainedRows = stats.RetainedRows,
                    DurationSeconds = stats.DurationSeconds,
                    MeanFps = stats.MeanFps,
                    OnePercentLowFps = stats.OnePercentLowFps,
                    MedianMs = stats.MedianMs,
                    P95Ms = stats.P95Ms,
                    P99Ms = stats.P99Ms,
                    WorstMs = stats.WorstMs,
                    HitchCountOver100Ms = stats.HitchCountOver100Ms,
                    HitchesPerMinute = stats.HitchesPerMinute,
                    MeanDrawsPerFrame = stats.MeanDrawsPerFrame
                };
            }

            if (includeRawLogExcerpt)
            {
                dto.OptionalRawLogExcerpt = ReadSanitizedLogExcerpt(rt?.RuntimeDir, sensitive);
            }

            var ser = new DataContractJsonSerializer(typeof(DiagnosticsReportDto));
            using (var ms = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, ownsStream: false, indent: true, indentChars: "  "))
                {
                    ser.WriteObject(writer, dto);
                    writer.Flush();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static string[] CollectSensitivePaths(LauncherSettings settings)
        {
            var sensitive = new List<string>();
            if (!string.IsNullOrWhiteSpace(settings?.RuntimeDir))
                sensitive.Add(settings.RuntimeDir);
            if (!string.IsNullOrWhiteSpace(settings?.TargetAppExe))
            {
                sensitive.Add(settings.TargetAppExe);
                string dir = Path.GetDirectoryName(settings.TargetAppExe);
                if (!string.IsNullOrWhiteSpace(dir)) sensitive.Add(dir);
            }
            return sensitive.ToArray();
        }

        private static SanitizedLogExcerptDto ReadSanitizedLogExcerpt(string runtimeDir, string[] sensitivePaths)
        {
            if (string.IsNullOrWhiteSpace(runtimeDir)) return null;
            string logsDir = Path.Combine(runtimeDir, "logs");
            if (!Directory.Exists(logsDir)) return null;

            string[] candidates =
            {
                Path.Combine(logsDir, "c0zy_launcher_run.log"),
                Path.Combine(logsDir, "last_run.log")
            };

            string chosen = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c))
                {
                    chosen = c;
                    break;
                }
            }

            if (chosen == null) return null;

            var excerpt = new SanitizedLogExcerptDto
            {
                SourceFileName = Path.GetFileName(chosen),
                ReviewedBeforeExport = true,
                Lines = new List<string>()
            };

            try
            {
                var ring = new Queue<string>(105);
                using (var fs = new FileStream(chosen, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (ring.Count >= 100) ring.Dequeue();
                        ring.Enqueue(line);
                    }
                }
                foreach (var l in ring)
                    excerpt.Lines.Add(SanitizeText(l, sensitivePaths));
            }
            catch
            {
                excerpt.Lines.Add("[Unable to read log file tail]");
            }

            return excerpt;
        }

        public static string SanitizeText(string input, params string[] explicitPaths)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            string result = input;

            if (explicitPaths != null)
            {
                Array.Sort(explicitPaths, (a, b) => (b?.Length ?? 0).CompareTo(a?.Length ?? 0));
                foreach (var p in explicitPaths)
                {
                    if (!string.IsNullOrWhiteSpace(p) && p.Length > 3)
                    {
                        result = Regex.Replace(result, Regex.Escape(p.Trim().TrimEnd('\\')), "<REDACTED_PATH>", RegexOptions.IgnoreCase);
                    }
                }
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
                result = Regex.Replace(result, Regex.Escape(userProfile), @"<USER_PROFILE>", RegexOptions.IgnoreCase);

            string userName = Environment.UserName;
            if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 2)
                result = Regex.Replace(result, @"(?<![A-Za-z0-9_])" + Regex.Escape(userName) + @"(?![A-Za-z0-9_])", "<USER>", RegexOptions.IgnoreCase);

            string machine = Environment.MachineName;
            if (!string.IsNullOrWhiteSpace(machine) && machine.Length >= 2)
                result = Regex.Replace(result, @"(?<![A-Za-z0-9_])" + Regex.Escape(machine) + @"(?![A-Za-z0-9_])", "<HOST>", RegexOptions.IgnoreCase);

            string domain = Environment.UserDomainName;
            if (!string.IsNullOrWhiteSpace(domain) && domain.Length >= 2 && !string.Equals(domain, machine, StringComparison.OrdinalIgnoreCase))
                result = Regex.Replace(result, @"(?<![A-Za-z0-9_])" + Regex.Escape(domain) + @"(?![A-Za-z0-9_])", "<DOMAIN>", RegexOptions.IgnoreCase);

            result = Regex.Replace(result, @"(?i)([A-Z]:\\Users\\)[^\\/\r\n\t""']+", "$1<USER>");
            result = Regex.Replace(result, @"(?i)\b[A-Z]:\\[^\r\n\t""'<>|]+", "<REDACTED_PATH>");
            result = Regex.Replace(result, @"\\\\[A-Za-z0-9._-]+\\[^\r\n\t""'<>|]+", "<REDACTED_UNC_PATH>");

            result = Regex.Replace(result, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", "<REDACTED_EMAIL>");
            result = Regex.Replace(result, @"\b(?:\d{1,3}\.){3}\d{1,3}\b", "<REDACTED_IP>");
            result = Regex.Replace(result, @"\b(?:[0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b", "<REDACTED_MAC>");
            result = Regex.Replace(result, @"(?i)(token|apikey|api_key|secret|password|bearer)\s*[:=]\s*[^\s""';]+", "$1=<REDACTED>");

            return result;
        }
    }
}