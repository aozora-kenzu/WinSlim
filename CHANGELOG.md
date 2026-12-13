# Changelog

All notable changes to **WinSlim** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-12-14

Initial portable Windows 10/11 runtime debloater and optimizer release.

### Added
- Native Windows optimization engine (`WinSlim.Core`) supporting Registry (HKLM/HKCU 64-bit), Windows Service Control Manager (`advapi32.dll`), Scheduled Tasks (`schtasks.exe`), and Power Plans (`powercfg.exe`).
- Verified catalog of 40 Windows 10/11 tweaks across 6 categories (`Privacy & Telemetry`, `UI & Shell`, `Services`, `Scheduled Tasks`, `Power & Performance`, `Network & Ads`) with 3 risk tiers (`Safe`, `Moderate`, `Advanced`) and 3 one-click presets (`Safe Recommended`, `Balanced Slim`, `Gaming / Low Latency`).
- Dedicated Windows Defender Control & Exclusions workspace (`Defender` sidebar module) featuring live Real-Time & Tamper Protection status detection, scan CPU load capping (`10%`/`15%`/`50%`), cloud telemetry disable, Path/Extension/Process Exclusions Manager with one-click developer exclusions, and Advanced Full Disable / Re-Enable policy controls with automatic deterministic backup.
- Instant `Personalize` workspace with 21 live toggles across 4 groups (`Theme & Visuals`, `Taskbar & Start Menu`, `File Explorer & Context Menu`, `Usability & Quality-of-Life`), covering Windows Dark Theme, Classic Full Context Menu (Windows 11), Left Taskbar Alignment, Clock Seconds, File Extensions, Hidden Files, Compact Mode, Sticky Keys, Verbose Boot, Explorer restart reminder banner, and 1-click Reset Defaults.
- Live state scanner (`Applied`, `Partial`, `Default`) and mandatory Dry-Run Preview modal showing exact before/after diffs before modifying Windows.
- Deterministic JSON snapshot backup and 1-click rollback in portable `data/backups/`, recording original existence (`Existed`) so newly created Registry values are cleanly deleted on restore.
- UWP & Provisioned Appx package manager with strict critical system allowlist protection (`Microsoft.WindowsStore`, `Microsoft.DesktopAppInstaller`, `Microsoft.WindowsTerminal`, `VCLibs`, `WindowsAppRuntime`, etc.) and `winget` reinstall option.
- Live Windows Services and Telemetry Scheduled Tasks inspector with direct Disable, Manual, and Toggle controls.
- Portable profile Export/Import (`JSON`) and Windows System Restore Point creation helper.
- Frameless Zed.dev-inspired Avalonia UI 12 desktop interface with strict GitHub Dark palette, collapsible left sidebar (`Ctrl+B`), embedded `IoskeleyMono` typography, embedded Hugeicons SVG icons, collapsible & vertically resizable Live Logs panel (with saved height & double-click reset), in-app toast notifications, custom confirmation/About modals, and DPI-aware centered startup + persistent multi-monitor validated window state (`data/window-state.json`).
- Mandatory `requireAdministrator` application manifest for seamless elevation on launch without fallback prompts.
- Isolated `xUnit` unit test suite (34 tests) covering catalog integrity, engine scan/apply/partial/revert flows, deterministic snapshot restore, Appx safety allowlist, Windows Defender control & Tamper Protection guardrails, Personalize live toggles, portable storage, DPI-aware window bounds validation, and log redaction.
- Automated `build.bat`, `scripts/publish.ps1`, and GitHub Actions CI & Release workflows producing single-file `WinSlim.exe`, portable ZIP archive, and SHA-256 checksums.
