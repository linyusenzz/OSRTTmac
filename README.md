# OSRTT macOS

macOS launcher and processing port for the Open Source Response Time Tool (OSRTT).
This repository focuses on the Mac desktop app, serial board control, raw result
processing, heatmap review, and local packaging scripts.

![OSRTT logo](assets/branding/icon_wide.png)

## Status

This port is usable for the main response-time workflow, but it is still a
work-in-progress validation build.

- Recommended capture window: `100ms`
- Known-bad capture window: `50ms` on the current Mac/UE/HID path
- Processing algorithm: aligned with the Windows implementation, including the
  extended 16-level gamma flow
- UI stack: Avalonia desktop app targeting macOS
- Hardware: requires an OSRTT-compatible board connected over USB serial

See [docs/porting-progress.zh-CN.md](docs/porting-progress.zh-CN.md) for the
current Chinese porting notes and test history.

## Requirements

- macOS 13 or newer
- Apple Silicon Mac (`osx-arm64`)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- OSRTT hardware and firmware
- A macOS build of the OSRTT/ResponseTimeTest Unreal test app

The Unreal project and staged app artifacts are intentionally not committed to
Git because they are large. The launcher searches common local build locations,
including:

- `~/Library/Application Support/OSRTT-UE5/Binaries/Mac/`
- `UE4 Project*/Binaries/Mac/`
- `UE5 Project*/Binaries/Mac/`
- `OSRTT/UE4 Project 5.7 - 5/Binaries/Mac/` for old local worktrees

## Quick Start

```bash
dotnet restore OSRTT.Mac.slnx
dotnet run --project src/OSRTT.MacApp/OSRTT.MacApp.csproj
```

Build only:

```bash
dotnet build OSRTT.Mac.slnx
```

## Packaging

Create a local `.app` bundle:

```bash
scripts/package-app.sh
```

Create distributable archives after the app bundle exists:

```bash
scripts/package-zip.sh
scripts/package-dmg.sh
```

Packaging output is written to `publish/`, which is ignored by Git.

## Repository Layout

```text
.
|-- src/
|   |-- OSRTT.Core/        # Shared processing, board, display, and platform contracts
|   `-- OSRTT.MacApp/      # Avalonia macOS launcher UI and macOS integrations
|-- scripts/               # Local packaging helpers for app/zip/dmg output
|-- docs/                  # Porting notes and templates
|-- assets/branding/       # Icons and upstream OSRTT visual assets
|-- OSRTT.Mac.slnx
`-- README.md
```

## Results and Data

The Mac app writes generated results under its runtime `Results/` directory and
keeps user settings/imports in the app data folder. Use the Results tab to import
existing CSV folders, inspect processed rows, generate heatmaps, and preview raw
waveforms.

The spreadsheet template is available at
[docs/templates/results-template.xlsx](docs/templates/results-template.xlsx).

## Upstream Project

OSRTT was originally created as an open-source monitor response-time testing
project for Windows, hardware, firmware, and documentation:

- Upstream docs: [andymanic.github.io/OSRTTDocs](https://andymanic.github.io/OSRTTDocs/)
- Project site: [osrtt.com](https://osrtt.com)

This repository keeps the Mac port as the primary source tree. For upstream
behavior and hardware documentation, use the official OSRTT links above.

## License

GPL-3.0. See [LICENSE](LICENSE).
