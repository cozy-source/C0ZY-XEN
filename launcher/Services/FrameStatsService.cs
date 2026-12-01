using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CozyXenLauncher.Models;

namespace CozyXenLauncher.Services
{
    public static class FrameStatsService
    {
        public static List<string> FindCompatibleCsvLogs(string runtimeDir)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(runtimeDir)) return results;

            string logsDir = Path.Combine(runtimeDir, "logs");
            if (!Directory.Exists(logsDir)) return results;

            try
            {
                var files = Directory.GetFiles(logsDir, "*.csv", SearchOption.TopDirectoryOnly);
                Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                foreach (var file in files)
                {
                    if (IsCompatibleCsv(file))
                        results.Add(file);
                }
            }
            catch
            {
                // Ignore read issues
            }

            return results;
        }

        public static bool IsCompatibleCsv(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return false;

            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs))
                {
                    string header = reader.ReadLine();
                    if (string.IsNullOrWhiteSpace(header)) return false;
                    var cols = header.Trim().Split(',');
                    return cols.Length >= 3 &&
                           string.Equals(cols[0].Trim(), "elapsed_s", StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(cols[1].Trim(), "dt_ms", StringComparison.OrdinalIgnoreCase) &&
                           string.Equals(cols[2].Trim(), "draws", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        public static FrameStatsResult Compute(string filePath, bool excludeWarmup)
        {
            if (!IsCompatibleCsv(filePath))
                throw new InvalidDataException("Selected CSV does not match expected format (elapsed_s,dt_ms,draws).");

            var retainedDt = new List<double>();
            double sumDt = 0;
            double sumDraws = 0;
            double maxElapsed = 0;
            double worstMs = 0;
            int totalRows = 0;
            int hitchCount = 0;

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(fs))
            {
                reader.ReadLine(); // skip header
                int lineNumber = 1;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split(',');
                    if (parts.Length < 3)
                        throw new InvalidDataException($"Malformed CSV row at line {lineNumber}: expected at least 3 columns.");

                    double elapsed, dt, draws;
                    if (!double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out elapsed) ||
                        !double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out dt) ||
                        !double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out draws))
                    {
                        throw new InvalidDataException($"Invalid numeric field in CSV row at line {lineNumber}.");
                    }

                    if (!IsFinite(elapsed) || elapsed < 0)
                        throw new InvalidDataException($"Invalid or non-finite elapsed_s ({parts[0]}) at line {lineNumber}.");

                    if (!IsFinite(dt) || dt <= 0.0)
                        throw new InvalidDataException($"Invalid, non-finite, or non-positive frame duration dt_ms ({parts[1]}) at line {lineNumber}.");

                    if (!IsFinite(draws) || draws < 0)
                        throw new InvalidDataException($"Invalid or non-finite draw count ({parts[2]}) at line {lineNumber}.");

                    totalRows++;
                    if (elapsed > maxElapsed) maxElapsed = elapsed;

                    if (excludeWarmup && elapsed < 30.0)
                        continue;

                    retainedDt.Add(dt);
                    sumDt += dt;
                    sumDraws += draws;
                    if (dt > worstMs) worstMs = dt;
                    if (dt > 100.0) hitchCount++;
                }
            }

            if (totalRows == 0)
                throw new InvalidDataException("CSV contains no valid frame timing rows.");

            var result = new FrameStatsResult
            {
                FilePath = filePath,
                FileName = Path.GetFileName(filePath),
                ExcludedWarmup = excludeWarmup,
                TotalRows = totalRows,
                RetainedRows = retainedDt.Count,
                DurationSeconds = Math.Round(maxElapsed, 3),
                SummedDtSeconds = Math.Round(sumDt / 1000.0, 3),
                WorstMs = Math.Round(worstMs, 3),
                HitchCountOver100Ms = hitchCount
            };

            if (retainedDt.Count == 0 || sumDt <= 0)
                return result;

            retainedDt.Sort();
            int n = retainedDt.Count;

            result.MeanFps = Math.Round((1000.0 * n) / sumDt, 2);
            result.MedianMs = Math.Round(NearestRank(retainedDt, 0.50), 3);
            result.P95Ms = Math.Round(NearestRank(retainedDt, 0.95), 3);
            result.P99Ms = Math.Round(NearestRank(retainedDt, 0.99), 3);

            int slowCount = Math.Max(1, (int)Math.Ceiling(n / 100.0));
            double slowSum = 0;
            for (int i = n - slowCount; i < n; i++)
                slowSum += retainedDt[i];

            double slowMean = slowSum / slowCount;
            result.OnePercentLowFps = slowMean > 0 ? Math.Round(1000.0 / slowMean, 2) : 0;

            double minutes = sumDt / 60000.0;
            result.HitchesPerMinute = minutes > 0 ? Math.Round(hitchCount / minutes, 2) : 0;
            result.MeanDrawsPerFrame = Math.Round(sumDraws / n, 0);

            return result;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double NearestRank(List<double> sorted, double percentile)
        {
            int n = sorted.Count;
            int idx = (int)Math.Ceiling(percentile * n) - 1;
            if (idx < 0) idx = 0;
            if (idx >= n) idx = n - 1;
            return sorted[idx];
        }
    }
}