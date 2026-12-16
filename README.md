<div align="center">

<img src="src/WinSlim.App/Assets/appicon.png" alt="WinSlim Logo" width="96" height="96" />

<h1>WinSlim v1 (v1.0.3)</h1>

<p><strong>Native Portable Windows 10/11 Runtime Debloater &amp; System Optimizer</strong><br />
Built with <strong>.NET 10</strong> + <strong>Avalonia UI 12</strong> &middot; Zero WebView2 Overhead &middot; Zed.dev Layout with Strict GitHub Dark Theme &amp; Ioskeley Mono</p>

<p>
  <a href="https://github.com/aozora-kenzu/WinSlim/actions/workflows/ci.yml"><img src="https://badges.botsec.dev/github/actions/workflow/status/aozora-kenzu/WinSlim/ci.yml?logo=githubactions&amp;logoColor=white" alt="CI" /></a>
  <a href="https://github.com/aozora-kenzu/WinSlim/actions/workflows/release.yml"><img src="https://badges.botsec.dev/github/actions/workflow/status/aozora-kenzu/WinSlim/release.yml?logo=githubactions&amp;label=release&amp;logoColor=white" alt="Release build" /></a>
  <a href="https://github.com/aozora-kenzu/WinSlim/releases"><img src="https://badges.botsec.dev/github/v/release/aozora-kenzu/WinSlim?logo=github&amp;logoColor=white" alt="Release" /></a>
  <a href="https://github.com/aozora-kenzu/WinSlim/commits/main"><img src="https://badges.botsec.dev/github/last-commit/aozora-kenzu/WinSlim?logo=github&amp;logoColor=white" alt="Last commit" /></a>
</p>

<p>
  <a href="LICENSE"><img src="https://badges.botsec.dev/github/license/aozora-kenzu/WinSlim?logo=github&amp;logoColor=white" alt="License" /></a>
  <a href="https://github.com/aozora-kenzu/WinSlim/releases"><img src="https://badges.botsec.dev/github/downloads/aozora-kenzu/WinSlim/total?logo=github&amp;logoColor=white" alt="Total downloads" /></a>
  <img src="https://badges.botsec.dev/badge/Windows-10%2F11-0078D4" alt="Windows 10/11" />
  <img src="https://badges.botsec.dev/badge/.NET-10-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 10" />
  <img src="https://badges.botsec.dev/badge/Avalonia-12.2-3fb950?logo=avaloniaui&amp;logoColor=white" alt="Avalonia 12.2" />
</p>

<p>
  <a href="https://t.me/AozoraKZ"><img src="https://badges.botsec.dev/badge/Telegram-2CA5E0?logo=telegram&amp;logoColor=white" alt="Telegram" /></a>
  <a href="mailto:aozora@botsec.dev"><img src="https://badges.botsec.dev/badge/Email-D14836?logo=gmail&amp;logoColor=white" alt="Email" /></a>
  <a href="https://botsec.dev"><img src="https://badges.botsec.dev/badge/Website-58a6ff?logo=googlechrome&amp;logoColor=white" alt="Website" /></a>
</p>

<br />

<img src="docs/screenshots/overview.png" alt="WinSlim System Overview" width="900" />

</div>

---

## Overview

**WinSlim v1** is a fast, 100% portable single-executable Windows 10/11 desktop utility for safely debloating telemetry, disabling unnecessary background services and scheduled tasks, managing UWP/Provisioned apps, and tuning system performance using **native Windows APIs** (`Microsoft.Win32.Registry`, Win32 SCM `advapi32.dll`, `ServiceController`, `schtasks.exe`, and `powercfg.exe`).

Compiled natively on **.NET 10** and **Avalonia UI 12**, WinSlim runs with zero WebView2/Electron bloat, zero `%AppData%` footprint, and mandatory `requireAdministrator` elevation. Every tweak batch displays an exact **Dry-Run Preview** and automatically captures a **deterministic JSON rollback snapshot** inside `data/backups/` before modifying Windows.

---

## Screenshots

| System Overview (`Overview` — Metrics & Presets) | System Tweaks (`Tweaks` — 77 Curated Optimizations) |
| :---: | :---: |
| <img src="docs/screenshots/overview.png" alt="System Overview and Curated Presets" /> | <img src="docs/screenshots/tweaks.png" alt="System Tweaks and Debloat Catalog" /> |
| **Personalize (`Personalize` — 37 Live Shell Toggles)** | **UWP & Provisioned Apps (`Apps` — Protected Allowlist)** |
| <img src="docs/screenshots/personalize.png" alt="Personalize and Windows Shell Toggles" /> | <img src="docs/screenshots/apps.png" alt="UWP and Provisioned Apps Manager" /> |
| **Windows Defender Control (`Defender` — Tuning & Exclusions)** | **Services & Scheduled Tasks (`Services & Tasks`)** |
| <img src="docs/screenshots/defender.png" alt="Windows Defender Control and Exclusions" /> | <img src="docs/screenshots/services-tasks.png" alt="Windows Services and Scheduled Tasks" /> |
| **Backups & Profiles (`Backups` — Deterministic Rollback)** | **Settings & Resizable Live Logs (`Settings` + Live Logs Dock)** |
| <img src="docs/screenshots/backups.png" alt="Backups, Rollback Snapshots and Profiles" /> | <img src="docs/screenshots/settings-logs.png" alt="Settings and Resizable Live Logs Dock" /> |

---

## Highlights

- **Curated 77-Tweak Catalog & 4 One-Click Presets**
  Verified optimizations across 7 categories (`Privacy & Telemetry`, `UI & Shell`, `Services`, `Scheduled Tasks`, `Power & Performance`, `Network & Ads`, `Security & Hardening`) with `Safe`, `Moderate`, and `Advanced` risk tiers plus `Safe Recommended`, `Balanced Slim`, `Gaming / Low Latency`, and `Developer Workstation` presets.
- **Windows Defender Control & Exclusions**
  Dedicated `Defender` workspace with live Real-Time & Tamper Protection inspection, background scan CPU cap (`10%`/`15%`/`50%`), Cloud/Sample telemetry toggle, Path/Extension/Process Exclusions Manager (with 1-click developer exclusions), and Advanced Full Disable/Re-Enable policies with automatic backup.
- **Personalize & Windows Shell Toggles**
  Dedicated `Personalize` page featuring 37 instant live options across 4 groups (`Theme & Visuals`, `Taskbar & Start Menu`, `File Explorer & Context Menu`, `Usability & Quality-of-Life`) plus a dedicated **Power & Battery Mode (`Default` ↔ `Best Performance`)** switcher synced with `Overview` presets, alongside Windows Dark Theme, Classic Full Context Menu (Windows 11), Left Taskbar Alignment, Taskbar Clock Seconds, File Extensions, Hidden Files, Compact Mode, Sticky Keys, Verbose Boot, native `sudo`, and 1-click Reset Defaults.
- **Live State Detection & Mandatory Dry-Run Preview**
  Scans current Windows state (`Applied`, `Partial`, `Default`, `NotApplicable`) and previews exact Registry, Service, Scheduled Task, and Power Plan diffs before execution.
- **Deterministic JSON Backup & 1-Click Rollback**
  Captures original values and existence flags (`Existed = true/false`) so rollback removes newly added Registry keys cleanly and restores previous startup modes. Also supports creating Windows System Restore Points and Exporting/Importing portable JSON profiles.
- **UWP & Provisioned Appx Manager with Strict System Allowlist**
  Identifies installed and provisioned bloatware while strictly protecting critical Windows packages (`Microsoft.WindowsStore`, `Microsoft.DesktopAppInstaller`, `Microsoft.WindowsTerminal`, `VCLibs`, `UI.Xaml`, `NET.Native`, `WindowsAppRuntime`, `SecHealthUI`) from accidental removal. Writes `AppxAllUserStore\Deprovisioned` anti-reinstall keys when deprovisioning and automatically clears them on `winget` reinstall.
- **Zed.dev Layout & Strict GitHub Dark Theme**
  Frameless custom titlebar with `ADMIN` indicator, collapsible left sidebar (`Ctrl+B`) (`Overview`, `Tweaks`, `Personalize`, `Apps`, `Defender`, `Services & Tasks`, `Backups`, `Settings`), collapsible & vertically resizable bottom Live Logs dock (with line wrapping, auto-scroll, and one-click `Copy`), embedded `IoskeleyMono` font, embedded Hugeicons SVG vectors, custom in-app toasts/modals, and DPI-aware centered startup with persistent multi-monitor window geometry (`data/window-state.json`).

---

## Supported Capabilities

| Area | Included Features |
| :--- | :--- |
| **Overview & Presets** | OS edition/build detection, CPU & live RAM metrics, Optimization Score, 4 built-in presets (including `Developer Workstation`) in a 2×2 grid with Dry-Run Preview, Explorer restart helper |
| **System Tweaks** | 77 verified tweaks across 7 categories with category/risk/status filters, real-time search, batch Preview & Apply, batch Revert, Advanced safety lock |
| **Personalize & Shell** | 37 instant live options including **Power & Battery Mode (`Default` ↔ `Best Performance`)** switcher synced with presets, Dark Theme, Classic Windows 11 Context Menu, Left Taskbar, Clock Seconds, File Extensions, Hidden Files, Compact Mode, Sticky Keys, Verbose Boot, native `sudo` & Reset Defaults |
| **Defender Control** | Live Real-Time & Tamper Protection status (with missing/inactive `WinDefend` detection), Scan CPU cap (`10%`/`15%`/`50%`), Cloud telemetry toggle, Path/Extension/Process Exclusions Manager, Full Disable/Re-Enable policies (Advanced) |
| **UWP / Appx Apps** | Installed & Provisioned package scanner, `Safe` / `Optional` / `Protected` badges, protected critical allowlist, batch removal with `Deprovisioned` anti-reinstall guard, `winget` reinstall |
| **Services & Tasks** | Live Win32 SCM service startup control (`Disable` / `Manual` across 21 services) and live telemetry Scheduled Task toggle (12 tasks) with pre-change auto-backup snapshots and `Advanced` safety guardrails |
| **Backups & Profiles** | Automatic pre-apply snapshots, manual full baseline snapshots, before/after inspector, 1-click restore, JSON profile Export/Import, Windows Restore Point |
| **Portable Architecture** | Single-file `WinSlim.exe`, all runtime files stored in local `data/`, automatic user-path/token redaction in logs, GitHub Releases update checker |

---

## Portable Setup & Directory Layout

1. Download either the standalone `WinSlim.exe` or `WinSlim-v1.0.3-win-x64-portable.zip` from Releases.
2. Verify file integrity with the accompanying `.sha256` checksum:
   ```powershell
   Get-FileHash .\WinSlim.exe -Algorithm SHA256
   ```
3. Place `WinSlim.exe` in any writable folder and launch it (Windows UAC prompts automatically via `requireAdministrator`).

```text
WinSlim/
├── WinSlim.exe
└── data/
    ├── settings.json
    ├── window-state.json
    ├── backups/
    │   └── snap-YYYYMMDD-HHmmss-*.json
    ├── exports/
    │   └── *.json
    └── logs/
        └── winslim-YYYY-MM-DD.log
```

---

## Build, Test & Publish from Source

### Prerequisites
- Windows 10 or Windows 11 (`x64`)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Quick Build & Test
```bat
build.bat
```
For CI or non-interactive terminals:
```bat
build.bat --no-pause
```

### Manual Commands
```powershell
dotnet test WinSlim.slnx -c Release
dotnet build WinSlim.slnx -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1
```

Artifacts are written to `dist\win-x64\WinSlim.exe` and `dist\win-x64\WinSlim.exe.sha256`.

---

## Solution Architecture

```text
WinSlim/
├── .github/
│   └── workflows/
│       ├── ci.yml
│       └── release.yml
├── build.bat
├── CHANGELOG.md
├── CHANGELOG_v1.0.0.md
├── CHANGELOG_v1.0.1.md
├── CHANGELOG_v1.0.2.md
├── CHANGELOG_v1.0.3.md
├── LICENSE
├── README.md
├── WinSlim.slnx
├── docs/
│   └── screenshots/
├── scripts/
│   ├── generate-icon.ps1
│   └── publish.ps1
├── src/
│   ├── WinSlim.Core/
│   │   ├── Models/
│   │   └── Services/
│   └── WinSlim.App/
│       ├── Assets/
│       ├── Controls/
│       ├── Converters/
│       ├── Styles/
│       ├── ViewModels/
│       └── Views/
└── tests/
    └── WinSlim.Core.Tests/
```

---

## Support & Links

- **Developer:** Aozora Kenzu
- **Organization:** AKZ Team
- **Email:** [aozora@botsec.dev](mailto:aozora@botsec.dev)
- **Website:** [https://botsec.dev](https://botsec.dev)
- **Telegram:** [@AozoraKZ](https://t.me/AozoraKZ)
- **Repository:** [aozora-kenzu/WinSlim](https://github.com/aozora-kenzu/WinSlim)

---

## License

Licensed under the **MIT License** — see [LICENSE](LICENSE) for details.
