# Changelog

All notable changes to **WinSlim** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.3] - 2026-12-16

Power & Battery Mode switcher in Personalize synced with Overview.

### Added
- **Power & Battery Mode Switcher (`Default` ↔ `Best Performance`)**: Added a dedicated live switcher card in `Personalize & Windows Shell` (`pers-battery-best-performance`) backed by Windows Power Overlay schemes (`00000000-0000-0000-0000-000000000000` Default/Balanced ↔ `ded574b5-45a0-4f42-8737-46345c09c238` Best Performance) via `powrprof.dll` (`PowerGetActualOverlayScheme` / `PowerSetActiveOverlayScheme`) wrapped in `IPowerOverlayAccessor` / `WindowsPowerOverlayAccessor`.
- **Overview Preset Synchronization (`perf-battery-best-performance`)**: Added `perf-battery-best-performance` (77th catalog tweak) using `TweakOperationKind.PowerOverlay` and linked it into the `Gaming / Low Latency` (`preset-gaming`) built-in preset, with full `PowerOverlaySnapshotEntry` deterministic backup/rollback support and automatic state synchronization with `Personalize`.
- **Unit Tests**: Added `InMemoryPowerOverlayAccessor` and `BatteryPowerModeSwitcher_ShouldToggleDefaultAndBestPerformance_AndSyncWithGamingPreset` covering live toggle, preset sync, and snapshot restore (`82` total passing tests).

### Fixed
- **PowerSchemes Registry `AccessDenied` Fix**: Replaced direct `HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes` registry writes (which are owned by `NT AUTHORITY\SYSTEM` and read-only for Administrators) with native `powrprof.dll` `PowerSetActiveOverlayScheme` calls so switching between `Default` and `Best Performance` works cleanly at runtime without `UnauthorizedAccessException`.

## [1.0.2] - 2026-12-16

Services/Tasks safety guards, Power Plan alias tracking, and compiled XAML.

### Added
- **Direct Service & Scheduled Task Auto-Backup (`TweakEngine`)**: Added `SetServiceStartupWithBackupAsync` and `SetScheduledTaskEnabledWithBackupAsync` so direct changes from the `Services & Tasks` workspace automatically capture deterministic JSON rollback snapshots in `data/backups/` when Auto-Backup is enabled.
- **`MainWindowViewModel` Automated Unit Tests**: Added `MainWindowViewModelTests` covering `AllowAdvancedTweaks` selection locking, `Services & Tasks` `Advanced` confirmation guardrails (`Spooler`), pre-change auto-backup snapshot creation, and settings persistence (growing the `xUnit` suite from 77 to 81 tests).

### Changed
- **Avalonia Compiled XAML Bindings & List Virtualization**: Enabled `<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>` with explicit `x:DataType` across all 10 AXAML views/templates, and enabled `VirtualizingStackPanel` UI virtualization on `Tweaks`, `Apps`, `Services & Tasks`, `Dry-Run Preview`, and `Live Activity Logs`.
- **Services & Tasks `Advanced` Safety Lock**: Enforced `AllowAdvancedTweaks` and explicit danger confirmation modals before disabling `Advanced`-risk services or scheduled tasks (such as `Spooler`) in `Services & Tasks`.
- Synced `app.manifest` `assemblyIdentity` version (`1.0.2.0`), removed unused `AppSettings.ConfirmBeforeApply` state, and preserved non-UI settings (`PowerSchemeAliases`) when saving UI preferences.

### Fixed
- **Modern Standby Duplicated Power Plan Detection**: Persisted and matched duplicated `powercfg /DUPLICATESCHEME` alias GUIDs (`AppSettings.PowerSchemeAliases`) in `TweakEngine` so Step C duplicated `High Performance` schemes report `Applied` accurately across localized Windows builds and reuse existing aliases instead of creating duplicate power plans on re-apply.
- **Desktop Spotlight Hive Consistency**: Added the matching `HKLM` `NewStartPanel` Spotlight entry to `pers-hide-desktop-spotlight` in `PersonalizeService` so toggling `Hide Desktop Spotlight Icon` stays in `Applied` sync (rather than `Partial`) with `ui-hide-desktop-spotlight` in `TweakCatalog`.

## [1.0.1] - 2026-12-14

Developer preset, 76 tweaks, 36 shell toggles, and CLIXML error fixes.

### Added
- **Developer Workstation Preset (`preset-developer`)**: Built-in `Safe` preset (48 tweaks) featuring Hugeicon `code.svg` and a balanced 2×2 Overview preset grid, enabling Windows Developer Mode, PowerShell `RemoteSigned`, Long Paths, native `sudo`, linked connections, and `.NET CLI` telemetry opt-out while keeping Visual Studio Diagnostics Hub (`diagnosticshub.standardcollector.service`), `WerSvc`, `Wecsvc`, `WSearch`, `SysMain`, mDNS/LLMNR, UWP background apps, Task View, and graceful DB/Docker shutdowns intact.
- **Expanded Tweaks & Personalize Catalog (AtlasOS v0.5.0 & ReviOS v26.10 Adaptations)**: Added 36 new curated tweaks (40 -> 76 total across 7 categories, adding `Security & Hardening`), 15 new Personalize live toggles (21 -> 36 total), 8 additional managed Services (21 total), and 2 additional Telemetry Scheduled Tasks (12 total).
- **Modern Windows 11 24H2/25H2/26H1 UWP Support**: Classified 16 new known UWP bloatware packages (`Copilot`, `Teams`, `Outlook`, `DevHome`, `CrossDevice`, etc.) and added `AppxAllUserStore\Deprovisioned` anti-reinstall registry guards with automatic cleanup prior to `winget` reinstall.
- **PowerShell Output & Error Sanitizer (`PowerShellHelper`)**: Added UTF-8 encoding enforcement, `$ProgressPreference = 'SilentlyContinue'`, `#< CLIXML` XML error extraction, and ANSI/spinner console output cleaner.
- **Live Activity Logs UX**: Enabled `SelectableTextBlock` with line wrapping, automatic scroll-to-latest entries, and a one-click `Copy` button.
- **Expanded Automated Test Suite**: Grew isolated `xUnit` suite from 34 to 77 tests (`PowerShellHelperTests`, `WindowsScheduledTaskAccessorTests`, `GitHubUpdateServiceTests`, plus extended `TweakCatalogValidationTests`, `WindowsDefenderServiceTests`, `AppxCatalogSafetyTests`, `PersonalizeServiceTests`, and `TweakEngineTests`).

### Changed
- Split `MainWindowViewModel` into 6 maintainable partial files (`MainWindowViewModel.cs`, `.Personalize.cs`, `.Defender.cs`, `.Appx.cs`, `.ServicesTasks.cs`, `.Backups.cs`).
- Improved `DefenderView` to detect missing or inactive `WinDefend` services, show a clear status banner with `NOT INSTALLED` / `N/A` metrics instead of misleading `50%`, disable live preference buttons when `WinDefend` is inactive, and allow Group Policy cloud telemetry tuning while Defender is stopped.
- Added optional `PortableStorageService` pre-change auto-backup support in `PersonalizeService` and per-scan scheduled task state caching in `TweakEngine`.

### Fixed
- Eliminated raw `#< CLIXML` PowerShell XML dumps in Live Activity Logs and Toast notifications from `WindowsDefenderService`, `AppxManagerService`, and `WindowsRestorePointService`.
- Fixed `ProcessRunner` stdout/stderr read races, child-tree cleanup on timeout/cancellation, and graceful error handling when executables (e.g., `winget.exe`) are missing.
- Fixed unsigned `REG_DWORD`/`REG_QWORD` read/write round-tripping and `Binary`/`MultiString` handling in `WindowsRegistryAccessor`.
- Fixed locale-independent Scheduled Task parsing via `schtasks /Query /XML`, `NotApplicable` tweak scanning, `DeleteSubKeyTreeOnRevert`/`Restore`, `powercfg /DUPLICATESCHEME` fallback, and `OperationCanceledException` propagation in `TweakEngine`.
- Isolated `defender-disable-policy` from `TweakCatalog.GetAll()`, made Tamper Protection verification fail-closed, removed global `.dll` developer exclusion, and verified `EnableDefenderFullAsync` exit state.
- Fixed provisioned-only Appx removal fallback, removed blanket `-ErrorAction SilentlyContinue` on Appx removal, normalized multiline logs to single lines in `LogService`, added missing `catch` blocks across ViewModel async commands, and synced `Overview` snapshot counters and `Tweaks` statuses after Backup and Services/Tasks actions.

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
