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
