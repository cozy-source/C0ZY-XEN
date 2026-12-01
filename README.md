<div align="center">

# C0ZY-XEN

**AMD-FIRST GRAPHICS COMPATIBILITY**

`PRE-ALPHA` · `WINDOWS X64` · `GPL-3.0-OR-LATER`

Performance. Stability. Compatibility.

</div>

---

## Overview

C0ZY-XEN is an independently maintained experimental
graphics compatibility project derived from RAZDA4A-XEN
and VIctory.

The project prioritizes Radeon hardware, native rendering
performance, consistent frame delivery, efficient memory
management, and rendering accuracy.

## Development Objectives

- Improve native rendering throughput.
- Reduce movement-related frame-time spikes.
- Optimize CPU-to-GPU command submission.
- Improve resource scheduling and memory management.
- Preserve rendering quality.
- Scale across modern AMD Radeon hardware.

## Current Features

- Custom texture deadline scheduling.
- Memory pool placement improvements.
- Ambient lighting timing corrections.
- Standalone Windows graphical launcher.
- Automatic hardware detection.
- Lightweight frame-time recording.
- Integrated performance statistics.
- Structured diagnostic exports.
- Runtime executable integrity verification.


## Launcher Interface

A lightweight Windows desktop interface for hardware detection,
runtime configuration, and performance diagnostics.

### Overview

![Overview](docs/images/launcher/launcher-overview.png)

### Settings

![Settings](docs/images/launcher/launcher-settings.png)

### Hardware Profiles

![Hardware Profiles](docs/images/launcher/launcher-hardware-profiles.png)

### Diagnostics

![Diagnostics](docs/images/launcher/launcher-diagnostics.png)

Displayed statistics illustrate an internal development
session, not guaranteed performance.

---

## Hardware Targets

| Graphics Card | VRAM | Status |
|---|---:|---|
| RX 6700 XT | 12 GB | Experimental |
| RX 7700 XT | 12 GB | Experimental |
| RX 7800 XT | 16 GB | Reference hardware |
| RX 7900 GRE | 16 GB | Planned testing |
| RX 7900 XT | 20 GB | Planned testing |
| RX 7900 XTX | 24 GB | Planned testing |
| RX 9070 | 16 GB | Planned testing |
| RX 9070 XT | 16 GB | Planned testing |

32 GB system memory is the initial reference target.
64 GB systems are a priority for extended-memory testing.

Hardware with less than 12 GB VRAM is outside the
current development scope.

## Reference Development System

| Component | Specification |
|---|---|
| CPU | AMD Ryzen 7 7700 |
| GPU | AMD Radeon RX 7800 XT |
| VRAM | 16 GB |
| RAM | 32 GB DDR5 |
| Platform | Windows 11 x64 |

## Performance Roadmap

- [x] Establish reference runtime
- [x] Implement standalone launcher
- [x] Implement frame-time diagnostics
- [ ] Improve movement-related frame pacing
- [ ] Validate additional Radeon hardware
- [ ] Improve rendering correctness
- [ ] Investigate compatible upstream optimizations
- [ ] Pursue sustained 40 native FPS in representative authorized workloads

Performance objectives are development targets,
not guaranteed results.

## Repository Structure

| Directory | Purpose |
|---|---|
| launcher/ | Standalone C# WPF launcher source |
| patches/ | Custom Rust runtime source modifications |

## Development Status

C0ZY-XEN is currently in pre-alpha development.

The runtime patches target upstream RAZDA4A-XEN
commit f7e5948.

This repository is not a complete standalone runtime
distribution. Compatibility testing remains limited.

## Distribution Policy

Only eligible source code and source modifications
are distributed.

Proprietary application files, extracted assets,
game-derived caches, and external runtime binaries
are not included.

Use only legally obtained, authorized test applications.

## Attribution

Maintained independently by **c0zy**.

Based on the engineering work of:

- RAZDA4A-XEN
- VIctory
- Their respective contributors

See CREDITS.md for additional attribution.

## License

GPL-3.0-or-later for eligible project source.

Upstream copyright notices and third-party rights
remain applicable.

---

<div align="center">

**C0ZY-XEN**

Built with a focus on Radeon.

</div>

