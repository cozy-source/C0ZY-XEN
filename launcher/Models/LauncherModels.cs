using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CozyXenLauncher.Models
{
    public sealed class GpuAdapterInfo
    {
        public string Name { get; set; } = string.Empty;
        public ulong DedicatedVramBytes { get; set; }
        public double DedicatedVramGb => Math.Round(DedicatedVramBytes / (1024.0 * 1024.0 * 1024.0), 1);
        public string DriverVersion { get; set; } = string.Empty;
        public bool IsAmd { get; set; }
        public bool IsRdna1OrOlder { get; set; }
    }

    public sealed class HardwareInfo
    {
        public string CpuName { get; set; } = "Unknown CPU";
        public int CpuCores { get; set; }
        public int CpuThreads { get; set; }
        public List<GpuAdapterInfo> Gpus { get; } = new List<GpuAdapterInfo>();
        public GpuAdapterInfo PrimaryGpu { get; set; }
        public ulong InstalledRamBytes { get; set; }
        public double InstalledRamGb => Math.Round(InstalledRamBytes / (1024.0 * 1024.0 * 1024.0), 1);
        public double FreeCommitGb { get; set; }
        public string OsCaption { get; set; } = "Windows";
        public string OsBuild { get; set; } = string.Empty;
        public DateTime DetectedAtUtc { get; set; }
    }

    public sealed class RuntimeInfo
    {
        public string RuntimeDir { get; set; } = string.Empty;
        public string RuntimeExePath { get; set; } = string.Empty;
        public bool RuntimeExeExists { get; set; }
        public string RuntimeVersion { get; set; } = "Unavailable";
        public string FileProductVersion { get; set; } = string.Empty;
        public bool VersionExecuted { get; set; }
        public bool IsTrustVerifiedByManifest { get; set; }
        public string RuntimeSha256 { get; set; } = string.Empty;
        public bool? MatchesSha256Sums { get; set; }
        public string ExpectedSha256FromSums { get; set; } = string.Empty;

        public int? WaveNumber { get; set; }
        public string WaveChannel { get; set; } = string.Empty;
        public string WaveCommit { get; set; } = string.Empty;
        public string WaveDate { get; set; } = string.Empty;
        public bool WaveJsonPresent { get; set; }

        public bool AgilitySdkPresent { get; set; }
        public string AgilityDllSha256 { get; set; } = string.Empty;
        public bool FidelityFxUpscalerPresent { get; set; }
        public bool FidelityFxFrameGenSupported { get; set; }
        public bool IsValidRuntimeFolder => RuntimeExeExists && AgilitySdkPresent && FidelityFxUpscalerPresent;
        public List<string> MissingComponents { get; } = new List<string>();
    }

    [DataContract]
    public sealed class LauncherSettings
    {
        [DataMember] public string RuntimeDir { get; set; } = string.Empty;
        [DataMember] public string TargetAppExe { get; set; } = string.Empty;
        [DataMember] public string ConsoleModel { get; set; } = "series-s";
        [DataMember] public string CompatibilityProfile { get; set; } = "reference";
        [DataMember] public bool ExitAfterLaunch { get; set; } = true;

        // Core settings (Reference defaults: 6 thin threads, 1 submit frame, 4 pipeline workers)
        [DataMember] public int ThinThreads { get; set; } = 6;
        [DataMember] public int SubmitFrames { get; set; } = 1;
        [DataMember] public int PipelineWorkers { get; set; } = 4;

        // Frame generation & presentation
        [DataMember] public bool FrameGenEnabled { get; set; } = true;
        [DataMember] public bool FrameGenHudless { get; set; } = true;
        [DataMember] public bool FrameGenAhead { get; set; } = true;
        [DataMember] public bool AllowTearing { get; set; } = true;
        [DataMember] public bool VSync { get; set; } = false;

        // Output resolution & window mode
        [DataMember] public string OutputResolution { get; set; } = string.Empty; // Empty = runtime default (3840x2160)
        [DataMember] public string WindowMode { get; set; } = "windowed";        // windowed | borderless | fullscreen

        // Advanced settings (hidden by default)
        [DataMember] public int JoinParts { get; set; } = 16;
        [DataMember] public bool HelperPriority { get; set; } = true;
        [DataMember] public bool PortDescriptors { get; set; } = true;
        [DataMember] public string FilePhysical { get; set; } = "auto";
        [DataMember] public bool OverlayEnabled { get; set; } = true;
        [DataMember] public string OverlayCorner { get; set; } = "top-right";
        [DataMember] public bool SkipIntro { get; set; } = true;
        [DataMember] public bool RecordFrameTimesCsv { get; set; } = true;
        [DataMember] public bool Phase2Profile { get; set; } = false;
        [DataMember] public bool HeapRecheck { get; set; } = true;
        [DataMember] public string PipelineWaitMs { get; set; } = string.Empty;
        [DataMember] public bool LaneCore { get; set; } = false;
        [DataMember] public bool ExperimentalCbv { get; set; } = false;

        public LauncherSettings Clone()
        {
            return (LauncherSettings)MemberwiseClone();
        }
    }

    public sealed class ValidationSummary
    {
        public bool IsValid => Errors.Count == 0;
        public List<string> Errors { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
    }

    public sealed class HardwareProfileTier
    {
        public string Category { get; set; } = string.Empty; // "VRAM" or "System RAM"
        public string Title { get; set; } = string.Empty;
        public string Classification { get; set; } = string.Empty;
        public string StatusBadge { get; set; } = "PROPOSED / INFO ONLY";
        public bool IsValidated { get; set; }
        public bool IsInformationalOnly { get; set; }
        public bool MatchesDetectedHardware { get; set; }
        public string Guidance { get; set; } = string.Empty;
    }

    public sealed class FrameStatsResult
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public bool ExcludedWarmup { get; set; }
        public int TotalRows { get; set; }
        public int RetainedRows { get; set; }
        public double DurationSeconds { get; set; }
        public double SummedDtSeconds { get; set; }
        public double MeanFps { get; set; }
        public double OnePercentLowFps { get; set; }
        public double MedianMs { get; set; }
        public double P95Ms { get; set; }
        public double P99Ms { get; set; }
        public double WorstMs { get; set; }
        public int HitchCountOver100Ms { get; set; }
        public double HitchesPerMinute { get; set; }
        public double MeanDrawsPerFrame { get; set; }
    }
}