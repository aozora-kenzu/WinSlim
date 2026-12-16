## [1.0.3] - 2026-12-16

Power & Battery Mode switcher in Personalize synced with Overview.

### Added
- **Power & Battery Mode Switcher (`Default` ↔ `Best Performance`)**: Added a dedicated live switcher card in `Personalize & Windows Shell` (`pers-battery-best-performance`) backed by Windows Power Overlay schemes (`00000000-0000-0000-0000-000000000000` Default/Balanced ↔ `ded574b5-45a0-4f42-8737-46345c09c238` Best Performance) via `powrprof.dll` (`PowerGetActualOverlayScheme` / `PowerSetActiveOverlayScheme`) wrapped in `IPowerOverlayAccessor` / `WindowsPowerOverlayAccessor`.
- **Overview Preset Synchronization (`perf-battery-best-performance`)**: Added `perf-battery-best-performance` (77th catalog tweak) using `TweakOperationKind.PowerOverlay` and linked it into the `Gaming / Low Latency` (`preset-gaming`) built-in preset, with full `PowerOverlaySnapshotEntry` deterministic backup/rollback support and automatic state synchronization with `Personalize`.
- **Unit Tests**: Added `InMemoryPowerOverlayAccessor` and `BatteryPowerModeSwitcher_ShouldToggleDefaultAndBestPerformance_AndSyncWithGamingPreset` covering live toggle, preset sync, and snapshot restore (`82` total passing tests).

### Fixed
- **PowerSchemes Registry `AccessDenied` Fix**: Replaced direct `HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes` registry writes (which are owned by `NT AUTHORITY\SYSTEM` and read-only for Administrators) with native `powrprof.dll` `PowerSetActiveOverlayScheme` calls so switching between `Default` and `Best Performance` works cleanly at runtime without `UnauthorizedAccessException`.
