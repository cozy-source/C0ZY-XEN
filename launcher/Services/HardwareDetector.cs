using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class HardwareDetector
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);

        public static HardwareInfo DetectOnce()
        {
            var info = new HardwareInfo
            {
                DetectedAtUtc = DateTime.UtcNow
            };

            DetectMemory(info);
            DetectOs(info);
            DetectCpu(info);
            DetectGpus(info);

            return info;
        }

        private static void DetectMemory(HardwareInfo info)
        {
            try
            {
                ulong kb;
                if (GetPhysicallyInstalledSystemMemory(out kb) && kb > 0)
                {
                    info.InstalledRamBytes = kb * 1024UL;
                }

                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref mem))
                {
                    if (info.InstalledRamBytes == 0)
                        info.InstalledRamBytes = mem.ullTotalPhys;
                    info.FreeCommitGb = Math.Round(mem.ullAvailPageFile / (1024.0 * 1024.0 * 1024.0), 1);
                }
            }
            catch
            {
                // Ignore and allow fallback
            }
        }

        private static void DetectOs(HardwareInfo info)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        var product = key.GetValue("ProductName") as string ?? "Windows";
                        var buildStr = key.GetValue("CurrentBuildNumber") as string ?? string.Empty;
                        int buildNum;
                        if (int.TryParse(buildStr, out buildNum) && buildNum >= 22000 && product.Contains("Windows 10"))
                        {
                            product = product.Replace("Windows 10", "Windows 11");
                        }
                        info.OsCaption = product;
                        info.OsBuild = buildStr;
                    }
                }
            }
            catch
            {
                info.OsCaption = "Windows";
            }
        }

        private static void DetectCpu(HardwareInfo info)
        {
            info.CpuThreads = Environment.ProcessorCount;
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    var regName = key?.GetValue("ProcessorNameString") as string;
                    if (!string.IsNullOrWhiteSpace(regName))
                    {
                        info.CpuName = Regex.Replace(regName.Trim(), @"\s+", " ");
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            try
            {
                int cores = 0;
                int threads = 0;
                using (var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        var name = (obj["Name"] as string ?? string.Empty).Trim();
                        if (!string.IsNullOrEmpty(name))
                        {
                            info.CpuName = Regex.Replace(name, @"\s+", " ");
                        }
                        cores += Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                        threads += Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                    }
                }
                if (cores > 0) info.CpuCores = cores;
                if (threads > 0) info.CpuThreads = threads;
            }
            catch
            {
                // Registry CPU name + Environment.ProcessorCount already populated
            }
        }

        private static void DetectGpus(HardwareInfo info)
        {
            try
            {
                const string classPath = @"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
                using (var root = Registry.LocalMachine.OpenSubKey(classPath))
                {
                    if (root != null)
                    {
                        foreach (var subName in root.GetSubKeyNames())
                        {
                            if (!Regex.IsMatch(subName, @"^\d{4}$"))
                                continue;

                            using (var sub = root.OpenSubKey(subName))
                            {
                                if (sub == null) continue;
                                var desc = Regex.Replace((sub.GetValue("DriverDesc") as string ?? string.Empty).Trim(), @"\s+", " ");
                                if (string.IsNullOrEmpty(desc)) continue;

                                ulong vram = ParseRegistryVram(sub.GetValue("HardwareInformation.qwMemorySize"))
                                          ?? ParseRegistryVram(sub.GetValue("HardwareInformation.MemorySize"))
                                          ?? 0UL;

                                var driverVer = (sub.GetValue("DriverVersion") as string ?? string.Empty).Trim();
                                bool isAmd = Regex.IsMatch(desc, @"AMD|Radeon", RegexOptions.IgnoreCase);
                                bool isOlder = isAmd && Regex.IsMatch(desc, @"RX\s*5\d{3}|RX\s*[45]\d{2}|Vega|R9\s|R7\s", RegexOptions.IgnoreCase);

                                info.Gpus.Add(new GpuAdapterInfo
                                {
                                    Name = desc,
                                    DedicatedVramBytes = vram,
                                    DriverVersion = driverVer,
                                    IsAmd = isAmd,
                                    IsRdna1OrOlder = isOlder
                                });
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            if (info.Gpus.Count == 0)
            {
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController"))
                    {
                        foreach (ManagementObject obj in searcher.Get())
                        {
                            var name = (obj["Name"] as string ?? string.Empty).Trim();
                            if (string.IsNullOrEmpty(name)) continue;

                            ulong vram = 0;
                            if (obj["AdapterRAM"] != null)
                            {
                                ulong.TryParse(obj["AdapterRAM"].ToString(), out vram);
                            }

                            bool isAmd = Regex.IsMatch(name, @"AMD|Radeon", RegexOptions.IgnoreCase);
                            bool isOlder = isAmd && Regex.IsMatch(name, @"RX\s*5\d{3}|RX\s*[45]\d{2}|Vega|R9\s|R7\s", RegexOptions.IgnoreCase);

                            info.Gpus.Add(new GpuAdapterInfo
                            {
                                Name = name,
                                DedicatedVramBytes = vram,
                                DriverVersion = (obj["DriverVersion"] as string ?? string.Empty).Trim(),
                                IsAmd = isAmd,
                                IsRdna1OrOlder = isOlder
                            });
                        }
                    }
                }
                catch
                {
                    // Ignore
                }
            }

            // Prefer discrete AMD Radeon adapter with largest dedicated VRAM (avoids picking CPU iGPU)
            info.PrimaryGpu = info.Gpus
                .OrderByDescending(g => g.IsAmd ? 1 : 0)
                .ThenByDescending(g => g.DedicatedVramBytes)
                .FirstOrDefault();
        }

        private static ulong? ParseRegistryVram(object raw)
        {
            if (raw == null) return null;
            if (raw is long l && l > 0) return (ulong)l;
            if (raw is ulong ul && ul > 0) return ul;
            if (raw is int i && i > 0) return (ulong)i;
            if (raw is byte[] bytes)
            {
                if (bytes.Length >= 8) return BitConverter.ToUInt64(bytes, 0);
                if (bytes.Length >= 4) return BitConverter.ToUInt32(bytes, 0);
            }
            return null;
        }

        public static List<HardwareProfileTier> BuildHardwareProfileTiers(HardwareInfo hw)
        {
            double vramGb = hw?.PrimaryGpu?.DedicatedVramGb ?? 0;
            double ramGb = hw?.InstalledRamGb ?? 0;

            bool matchBelow12 = vramGb > 0 && vramGb < 10.5;
            bool match12 = vramGb >= 10.5 && vramGb < 14.0;
            bool match16 = vramGb >= 14.0 && vramGb <= 18.5;
            bool match20_24 = vramGb > 18.5 && vramGb <= 26.0;

            bool match32 = ramGb >= 28.0 && ramGb <= 40.0;
            bool match64 = ramGb >= 56.0;

            return new List<HardwareProfileTier>
            {
                new HardwareProfileTier
                {
                    Category = "VRAM",
                    Title = "Below 12 GB VRAM",
                    Classification = "Outside Current Development Scope",
                    StatusBadge = "OUTSIDE SCOPE",
                    IsValidated = false,
                    IsInformationalOnly = true,
                    MatchesDetectedHardware = matchBelow12,
                    Guidance = "Proposed tier boundary only. GPUs below 12 GB VRAM are outside the current C0ZY-XEN development scope. No hardware-specific allocation overrides are applied."
                },
                new HardwareProfileTier
                {
                    Category = "VRAM",
                    Title = "12 GB VRAM",
                    Classification = "Proposed — Experimental",
                    StatusBadge = "PROPOSED / INFO ONLY",
                    IsValidated = false,
                    IsInformationalOnly = true,
                    MatchesDetectedHardware = match12,
                    Guidance = "Proposed experimental compatibility tier (not yet hardware-validated). Preserves reference defaults with zero untested allocation changes."
                },
                new HardwareProfileTier
                {
                    Category = "VRAM",
                    Title = "16 GB VRAM",
                    Classification = "Tested Reference Hardware",
                    StatusBadge = "TESTED REFERENCE",
                    IsValidated = true,
                    IsInformationalOnly = false,
                    MatchesDetectedHardware = match16,
                    Guidance = "Tested reference hardware (AMD Radeon RX 7800 XT 16 GB). Uses the preserved C0ZY-XEN Reference Profile: 6 translation workers, 1 submission frame ahead, 4 pipeline workers, and full preserved runtime defaults."
                },
                new HardwareProfileTier
                {
                    Category = "VRAM",
                    Title = "20–24 GB VRAM",
                    Classification = "Proposed — Enthusiast Target",
                    StatusBadge = "PROPOSED / INFO ONLY",
                    IsValidated = false,
                    IsInformationalOnly = true,
                    MatchesDetectedHardware = match20_24,
                    Guidance = "Proposed enthusiast compatibility tier (informational only). No untested VRAM pool or budget overrides are injected; runs with reference defaults."
                },
                new HardwareProfileTier
                {
                    Category = "System RAM",
                    Title = "32 GB System RAM",
                    Classification = "Tested Reference Hardware",
                    StatusBadge = "TESTED REFERENCE",
                    IsValidated = true,
                    IsInformationalOnly = false,
                    MatchesDetectedHardware = match32,
                    Guidance = "Tested initial reference system memory (32 GB DDR5). Preserves reference residency and scratch retention settings (VICTORY_RESIDENCY=1, VICTORY_SEGMENT_TIGHT=92, VICTORY_SCRATCH_SPARE_MB=16)."
                },
                new HardwareProfileTier
                {
                    Category = "System RAM",
                    Title = "64 GB System RAM",
                    Classification = "Proposed — Extended-Memory Testing",
                    StatusBadge = "PROPOSED / INFO ONLY",
                    IsValidated = false,
                    IsInformationalOnly = true,
                    MatchesDetectedHardware = match64,
                    Guidance = "Proposed extended-memory testing tier (informational only). Does not apply unverified scratch or pool retention increases; preserves reference defaults."
                }
            };
        }
    }
}