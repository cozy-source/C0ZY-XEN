# C0ZY-XEN Official Launcher

Lightweight Windows desktop launcher for the **C0ZY-XEN** AMD-first graphics compatibility runtime, built in C# and WPF on `.NET Framework 4.8` (`x64`) with zero third-party dependencies.

## Features

- **Overview**: One-shot detection of CPU, primary GPU, dedicated VRAM, and installed RAM (no continuous polling); static runtime inspection (`PE` metadata, `WAVE.json`, `SHA256SUMS.txt`) without automatic binary execution; explicit trust-gated binary `--version` verification with bounded stream-safe timeout; active compatibility profile display; authorized test application selector (`MicrosoftGame.config` validated); and a prominent launch button with optional exit-after-launch.
- **Settings**: Preserved C0ZY-XEN reference defaults matching `C0ZY-SixThreads-Submit1.bat` (`VICTORY_THIN_THREADS=6`, `VICTORY_SUBMIT_FRAMES=1`, `VICTORY_PIPELINE_WORKERS=4` plus all preserved runtime environment keys), FidelityFX Frame Generation controls where supported by the runtime folder, validated output display mode (`VICTORY_DISPLAY_MODE`) and window mode (`VICTORY_WINDOW_MODE`), hidden-by-default Advanced Settings with decoupled lightweight CSV frame-time recording (`VICTORY_FRAME_TIMES_FILE`) vs Phase 2 deep profiling (`VICTORY_PHASE2_PROFILE`), Restore Reference Defaults, and pre-apply validation.
- **Hardware Profiles**: Clearly distinguishes tested reference hardware (`16 GB VRAM` RX 7800 XT, `32 GB System RAM` DDR5) from proposed informational tiers (`Below 12 GB Outside Current Development Scope`, `12 GB Experimental`, `20–24 GB Enthusiast Target`, `64 GB Extended-Memory Testing`). Proposed tiers introduce zero hardware-specific allocation overrides.
- **Diagnostics**: Log directory shortcut, runtime/Agility/launcher SHA-256 display, strict CSV frame-time statistics parser (`elapsed_s,dt_ms,draws`, rejecting invalid/non-finite/non-positive durations) with optional `< 30 s` warmup exclusion, and structured allowlisted JSON report export (optional sanitized raw log excerpt disabled by default and requiring preview review).

## Independence from Reference Installation

This project does not modify the preserved reference installation (`Wave13-Custom-001`), its executable, caches, saves, or `.bat` configuration files. Runtime environment variables are passed in-memory when launching `RAZDA4A_XEN.exe`, and launcher preferences are stored separately under `%LOCALAPPDATA%\C0ZY-XEN-Launcher\settings.json`.

## Build Instructions

### Prerequisites

- Windows 10 or Windows 11 (`x64`)
- Visual Studio 2022 Build Tools (`MSBuild 17.x` + Roslyn C# compiler) and `.NET Framework 4.8`

### Release Build

From the launcher project directory in PowerShell:

```powershell
& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe" `
  ".\C0ZY-XEN-Launcher.csproj" `
  /p:Configuration=Release /p:Platform=x64 /nologo /v:m
```

Output executable:

- `bin\Release\C0ZY-XEN-Launcher.exe`

### Validation Self-Test

Run the built-in non-invasive self-test suite:

```powershell
.\bin\Release\C0ZY-XEN-Launcher.exe --self-test "$env:TEMP\c0zy_selftest.log"
```
