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
