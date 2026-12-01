using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class RuntimeInspector
    {
        public const string ReferenceRuntimeFolderName = "Wave13-Custom-001";

        [DataContract]
        private sealed class WaveJsonDto
        {
            [DataMember(Name = "wave")] public int? Wave { get; set; }
            [DataMember(Name = "channel")] public string Channel { get; set; }
            [DataMember(Name = "commit")] public string Commit { get; set; }
            [DataMember(Name = "date")] public string Date { get; set; }
        }

        public static string DiscoverDefaultRuntimeDir()
        {
            var roots = new[]
            {
                Path.GetDirectoryName(typeof(RuntimeInspector).Assembly.Location),
                AppDomain.CurrentDomain.BaseDirectory
            };

            foreach (var raw in roots)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string baseDir = raw.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (File.Exists(Path.Combine(baseDir, "RAZDA4A_XEN.exe")))
                    return baseDir;

                var cur = new DirectoryInfo(baseDir);
                for (int i = 0; i < 5 && cur != null; i++, cur = cur.Parent)
                {
                    string candidate = Path.Combine(cur.FullName, ReferenceRuntimeFolderName);
                    if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "RAZDA4A_XEN.exe")))
                        return candidate;
                }
            }

            return string.Empty;
        }

        public static RuntimeInfo Inspect(string runtimeDir)
        {
            var info = new RuntimeInfo
            {
                RuntimeDir = runtimeDir ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(runtimeDir) || !Directory.Exists(runtimeDir))
            {
                info.MissingComponents.Add("Runtime directory not found");
                return info;
            }

            string exePath = Path.Combine(runtimeDir, "RAZDA4A_XEN.exe");
            info.RuntimeExePath = exePath;
            info.RuntimeExeExists = File.Exists(exePath);
            if (!info.RuntimeExeExists)
                info.MissingComponents.Add("RAZDA4A_XEN.exe");

            string agilityPath = Path.Combine(runtimeDir, "D3D12", "D3D12Core.dll");
            info.AgilitySdkPresent = File.Exists(agilityPath);
            if (!info.AgilitySdkPresent)
                info.MissingComponents.Add(@"D3D12\D3D12Core.dll");
            else
                info.AgilityDllSha256 = ComputeSha256(agilityPath);

            string upscalerPath = Path.Combine(runtimeDir, "fidelityfx", "amd_fidelityfx_upscaler_dx12.dll");
            info.FidelityFxUpscalerPresent = File.Exists(upscalerPath);
            if (!info.FidelityFxUpscalerPresent)
                info.MissingComponents.Add(@"fidelityfx\amd_fidelityfx_upscaler_dx12.dll");

            string fgDll = Path.Combine(runtimeDir, "fidelityfx", "amd_fidelityfx_framegeneration_dx12.dll");
            string fgLoader = Path.Combine(runtimeDir, "fidelityfx", "amd_fidelityfx_loader_dx12.dll");
            info.FidelityFxFrameGenSupported = File.Exists(fgDll) && File.Exists(fgLoader);

            ReadWaveJson(runtimeDir, info);

            if (info.RuntimeExeExists)
            {
                info.RuntimeSha256 = ComputeSha256(exePath);
                CompareSha256Sums(runtimeDir, info);
                info.IsTrustVerifiedByManifest = info.MatchesSha256Sums == true;
                info.FileProductVersion = ReadStaticFileVersion(exePath);

                // Passive inspection NEVER executes RAZDA4A_XEN.exe automatically.
                info.VersionExecuted = false;
                if (!string.IsNullOrWhiteSpace(info.FileProductVersion))
                    info.RuntimeVersion = $"PE v{info.FileProductVersion} (unexecuted)";
                else if (info.WaveJsonPresent && info.WaveNumber.HasValue)
                    info.RuntimeVersion = $"Wave {info.WaveNumber} ({info.WaveCommit}, unexecuted)";
                else
                    info.RuntimeVersion = "Static inspection only (not executed)";
            }

            return info;
        }

        public static string QueryRuntimeVersionTrusted(string exePath, bool userExplicitlyTrusted, int timeoutMs = 2000)
        {
            if (!userExplicitlyTrusted)
                throw new UnauthorizedAccessException("Explicit user trust is required before executing the runtime binary for version inspection.");

            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                throw new FileNotFoundException("Runtime executable not found.", exePath);

            string fileName = Path.GetFileName(exePath);
            if (!string.Equals(fileName, "RAZDA4A_XEN.exe", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fileName, "victory.exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Refused to execute unrecognized binary name for version query.");
            }

            bool timedOut;
            int exitCode;
            string output = RunBoundedProcess(exePath, "--version", timeoutMs, out timedOut, out exitCode);
            if (timedOut)
                return $"Timed out after {timeoutMs} ms";

            if (exitCode != 0 && string.IsNullOrWhiteSpace(output))
                return $"Exited with code {exitCode}";

            return string.IsNullOrWhiteSpace(output) ? "Unknown" : output;
        }

        public static string RunBoundedProcess(string fileName, string arguments, int timeoutMs, out bool timedOut, out int exitCode)
        {
            timedOut = false;
            exitCode = -1;
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();

            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var proc = new Process { StartInfo = psi })
            using (var outDone = new ManualResetEventSlim(false))
            using (var errDone = new ManualResetEventSlim(false))
            {
                proc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) outDone.Set();
                    else if (stdout.Length < 4096) stdout.AppendLine(e.Data);
                };
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) errDone.Set();
                    else if (stderr.Length < 4096) stderr.AppendLine(e.Data);
                };

                if (!proc.Start())
                    return "Unavailable";

                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                if (!proc.WaitForExit(Math.Max(100, timeoutMs)))
                {
                    timedOut = true;
                    try { proc.Kill(); } catch { }
                    try { proc.CancelOutputRead(); } catch { }
                    try { proc.CancelErrorRead(); } catch { }
                    proc.WaitForExit(500);
                    return string.Empty;
                }

                // Wait briefly for async stream drains to finish after process exit
                outDone.Wait(250);
                errDone.Wait(250);
                exitCode = proc.ExitCode;
                string result = stdout.ToString().Trim();
                if (string.IsNullOrEmpty(result))
                    result = stderr.ToString().Trim();
                return result;
            }
        }

        private static string ReadStaticFileVersion(string exePath)
        {
            try
            {
                var fvi = FileVersionInfo.GetVersionInfo(exePath);
                if (!string.IsNullOrWhiteSpace(fvi.ProductVersion))
                    return fvi.ProductVersion.Trim();
                if (!string.IsNullOrWhiteSpace(fvi.FileVersion))
                    return fvi.FileVersion.Trim();
            }
            catch
            {
                // Ignore missing PE version resource
            }
            return string.Empty;
        }

        public static string ComputeSha256(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return string.Empty;

            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(fs);
                    var sb = new StringBuilder(hash.Length * 2);
                    foreach (byte b in hash)
                        sb.Append(b.ToString("x2"));
                    return sb.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void ReadWaveJson(string runtimeDir, RuntimeInfo info)
        {
            string wavePath = Path.Combine(runtimeDir, "WAVE.json");
            if (!File.Exists(wavePath)) return;

            try
            {
                byte[] bytes = File.ReadAllBytes(wavePath);
                var ser = new DataContractJsonSerializer(typeof(WaveJsonDto));
                using (var ms = new MemoryStream(bytes))
                {
                    var dto = ser.ReadObject(ms) as WaveJsonDto;
                    if (dto != null)
                    {
                        info.WaveJsonPresent = true;
                        info.WaveNumber = dto.Wave;
                        info.WaveChannel = dto.Channel ?? string.Empty;
                        info.WaveCommit = dto.Commit ?? string.Empty;
                        info.WaveDate = dto.Date ?? string.Empty;
                    }
                }
            }
            catch
            {
                // Ignore malformed optional WAVE.json
            }
        }

        private static void CompareSha256Sums(string runtimeDir, RuntimeInfo info)
        {
            if (string.IsNullOrEmpty(info.RuntimeSha256)) return;
            string sumsPath = Path.Combine(runtimeDir, "SHA256SUMS.txt");
            if (!File.Exists(sumsPath)) return;

            try
            {
                foreach (var line in File.ReadAllLines(sumsPath, Encoding.UTF8))
                {
                    if (line.IndexOf("RAZDA4A_XEN.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string token = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                        if (!string.IsNullOrEmpty(token))
                        {
                            info.ExpectedSha256FromSums = token.ToLowerInvariant();
                            info.MatchesSha256Sums = string.Equals(token, info.RuntimeSha256, StringComparison.OrdinalIgnoreCase);
                        }
                        break;
                    }
                }
            }
            catch
            {
                // Ignore
            }
        }
    }
}