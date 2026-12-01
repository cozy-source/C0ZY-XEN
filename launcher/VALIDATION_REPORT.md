# C0ZY-XEN Official Launcher — Validation Report

## Build Summary

- **Target**: `bin\Release\C0ZY-XEN-Launcher.exe`
- **Framework**: `.NET Framework 4.8` (`x64` WPF, Per-Monitor DPI v2 manifest)
- **Toolchain**: Visual Studio 2022 Build Tools `MSBuild 17.14.60` (zero NuGet / third-party dependencies; portable targeting properties using standard `.NET Framework 4.8` reference assemblies with automatic `$(SystemRoot)` fallback)
- **Executable Size**: `154,624` bytes
- **SHA-256**: `e3fc6961b7dfd471b5eea298e72f3c634a6de0619881c868da3ce98d4de2220b`

## Release-Readiness Audit Fixes Verified

1. **Decoupled Frame-Time CSV Recording (`SettingsService.cs`, `LauncherModels.cs`, `MainWindow.xaml`)**:
   - Separated `RecordFrameTimesCsv` (`VICTORY_FRAME_TIMES_FILE`) from `Phase2Profile` (`VICTORY_PHASE2_PROFILE`), preserving lightweight frame-time CSV logging (`VICTORY_PHASE2_PROFILE=0`) without enabling deep profiling overhead.
2. **Exact Reference Environment Parity & Authorized Workload Validation (`SelfTestRunner.cs`)**:
   - Parsed all `VICTORY_*` assignments from `Wave13-Custom-001\C0ZY-SixThreads-Submit1.bat` sequentially.
   - Normalized the 6 installation-specific path variables (`VICTORY_GAME_DIR`, `VICTORY_CACHE_DIR`, `VICTORY_DATA_DIR`, `VICTORY_FIDELITYFX_DIR`, `VICTORY_LOG_FILE`, `VICTORY_FRAME_TIMES_FILE`) separately and asserted exact paths.
   - Verified 0 missing, 0 extra, and 0 differing entries across all 78 non-path `VICTORY_*` variables (`TotalNonPath=78 Missing=0 Extra=0 Differing=0`).
   - Verified authorized workload validation passes with `MicrosoftGame.config` and rejects unauthorized executables without `MicrosoftGame.config`.
3. **Trust-Gated & Deadlock-Free Version Inspection (`RuntimeInspector.cs`)**:
   - Passive `Inspect(runtimeDir)` uses static PE metadata, `WAVE.json`, and `SHA256SUMS.txt` without executing the binary (`VersionExecuted == false`).
   - Explicit `QueryRuntimeVersionTrusted` refuses untrusted calls (`UnauthorizedAccessException`) and executes `--version` only upon manifest match or explicit user trust, using async stdout/stderr event draining and bounded process termination (`Elapsed=368ms` on 350 ms timeout test).
4. **Structured Allowlisted Diagnostics Export (`DiagnosticsService.cs`, `MainWindow.xaml`)**:
   - Default report export emits allowlisted structured JSON (`report_mode="allowlisted_structured_only"`) with zero personal paths, usernames, hostnames, IPs, MACs, emails, or raw log lines.
   - Raw log excerpts are opt-in (`ChkIncludeLogExcerpt` unchecked by default) and require explicit user confirmation after reviewing the sanitized preview.
5. **Strict CSV Duration Validation (`FrameStatsService.cs`)**:
   - Rejects (`InvalidDataException`) malformed rows, non-finite values (`NaN`, `Infinity`), negative timestamps/draws, and non-positive frame durations (`dt_ms <= 0`).
6. **Build & Path Portability (`C0ZY-XEN-Launcher.csproj`, `RuntimeInspector.cs`, `MainWindow.xaml.cs`)**:
   - Replaced hardcoded drive paths with relative assembly-directory discovery and MSBuild standard targeting fallback properties.
7. **Accurate Hardware Tier Distinction & Copy (`HardwareDetector.cs`, `SettingsService.cs`)**:
   - Removed `"Zero-Latency"` wording and clearly separated **Tested Reference Hardware** (`16 GB VRAM`, `32 GB System RAM`) from **Proposed / Informational Only** compatibility tiers (`Below 12 GB Outside Current Scope`, `12 GB Experimental`, `20–24 GB Enthusiast Target`, `64 GB Extended-Memory Testing`).

## Validation Results

- **Automated Self-Tests (`--self-test`)**: 25/25 `[PASS]` (`SelfTestExitCode=0`), including full 78-key non-path + 6-key path parity with `C0ZY-SixThreads-Submit1.bat`, CSV duration rejection tests, trust refusal & bounded timeout tests, structured JSON diagnostics checks, and `lightweight_frames.csv` parity (`11397/13053` rows, `18.62` FPS, `5.44` 1% low).
- **Live WPF GUI Validation**: 15/15 `[PASS]` (`GuiValidationExitCode=0`, `Errors=0`), verifying custom icon, static unexecuted runtime display, empty `TargetAppExe`, `800x540` resize, all four tabs (`Overview`, `Settings`, `Hardware Profiles`, `Diagnostics`), decoupled CSV/Phase2 checkboxes, and structured allowlisted JSON preview.
- **Standalone EXE Launch Check**: `ExeAliveAndHasWindow=True`, `Title='C0ZY-XEN Launcher'`, `LastErrorLogExists=False`.
- **Preserved Reference Runtime Integrity**: `Wave13-Custom-001\RAZDA4A_XEN.exe` SHA-256 unchanged (`49136496e6e0096a724787380ccd1c4a1e9a6d1b7457ddcc30ce55bbc2de9238`).
