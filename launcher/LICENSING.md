# Dependencies and Licensing

## Third-Party Dependencies

**None.** `C0ZY-XEN-Launcher` uses zero NuGet packages and zero third-party libraries.

## Platform & Framework Assemblies

All referenced assemblies are part of the standard Microsoft Windows `.NET Framework 4.8` runtime and WPF presentation stack:

- `System`
- `System.Core`
- `System.Management` (WMI processor query fallback)
- `System.Runtime.Serialization` (`DataContractJsonSerializer` & `JsonReaderWriterFactory` for settings, `WAVE.json`, and structured diagnostics JSON)
- `System.Xml`
- `System.Xaml`
- `WindowsBase`
- `PresentationCore`
- `PresentationFramework`

## Build Toolchain

- Microsoft Visual Studio 2022 Build Tools (`MSBuild 17.14` + Roslyn C# compiler)
- Standard `.NET Framework 4.8` targeting assemblies (`Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8`, with automatic fallback to `$(SystemRoot)\Microsoft.NET\Framework64\v4.0.30319` when the standalone targeting pack is not present)

## Runtime Boundary

`C0ZY-XEN-Launcher` is a standalone launcher process and does not link against, modify, or redistribute the external Rust runtime (`RAZDA4A_XEN.exe`), Agility SDK DLLs (`D3D12Core.dll`), AMD FidelityFX DLLs, or any proprietary application assets. Refer to the preserved runtime installation's `LICENSE` file (GPL-3.0-or-later) for the licensing terms of the external compatibility runtime.
