# AGENTS.md — WinSlim Project Rules

File ini berisi spesifikasi dan aturan khusus untuk project **WinSlim** (melengkapi standar global `apps_build/AGENTS.md`).

## Tujuan & Lingkup Aplikasi

**WinSlim** adalah aplikasi desktop portable single-file (`.exe`) untuk optimasi dan debloat **Windows 10 / 11** secara runtime melalui API native Windows (`Microsoft.Win32.Registry`, Win32 SCM `advapi32.dll`, `ServiceController`, `schtasks.exe`, `powercfg.exe`, dan PowerShell terkontrol untuk paket Appx/Provisioned & System Restore Point).

## Aturan Khusus WinSlim

- **Wajib Hak Administrator:** `src/WinSlim.App/app.manifest` selalu menggunakan `<requestedExecutionLevel level="requireAdministrator" uiAccess="false" />` agar seluruh operasi Registry HKLM, Windows Services, Scheduled Tasks, dan Provisioned Appx berjalan langsung tanpa elevation fallback.
- **Portabilitas Konfigurasi Aplikasi:** Semua state aplikasi (`settings.json`, `window-state.json`, `backups/*.json`, `exports/*.json`, `logs/*.log`) wajib disimpan di folder `data/` di sebelah `WinSlim.exe`. Aplikasi tidak pernah menulis konfigurasi internalnya sendiri ke Registry atau `%AppData%`.
- **Snapshot & Rollback Deterministik:**
  - Setiap operasi *Apply* wajib membuat snapshot JSON terlebih dahulu di `data/backups/` (jika opsi auto-backup aktif) sebelum memodifikasi sistem.
  - Snapshot Registry wajib menyimpan status `Existed` (`true`/`false`), `ValueKind`, dan nilai asli agar proses *Revert* menghapus value baru yang sebelumnya tidak ada.
  - Snapshot Service wajib menyimpan `StartupType` awal sebelum diubah.
- **Proteksi Sistem (Safety Guardrails):**
  - Jangan menyertakan tweak yang mematikan Windows Defender, Firewall inti, atau Windows Update pada preset default (`Safe Recommended`, `Balanced Slim`, `Gaming / Low Latency`).
  - Kontrol Windows Defender tersedia secara terpisah melalui modul khusus **Defender Control** (Tuning CPU Cap, Cloud Telemetry, Exclusions Manager, serta opsi Full Disable/Re-Enable tingkat `Advanced` dengan pengecekan live *Tamper Protection* dan auto-backup deterministik).
  - Paket sistem kritis (`Microsoft.WindowsStore`, `Microsoft.DesktopAppInstaller`, `Microsoft.WindowsTerminal`, `Microsoft.VCLibs*`, `Microsoft.UI.Xaml*`, `Microsoft.NET.Native*`, `Microsoft.WindowsAppRuntime*`, `Microsoft.SecHealthUI`, `Microsoft.StorePurchaseApp`, `Microsoft.VP9VideoExtensions`, `Microsoft.WebMediaExtensions`) wajib masuk allowlist terlindungi (*Protected*) dan tidak boleh dihapus oleh batch action.
  - Tweak tingkat `Advanced` hanya bisa dipilih/diterapkan setelah opsi *Allow Advanced Tweaks* diaktifkan atau melalui konfirmasi eksplisit di Dry-Run Preview / Modal Konfirmasi.
- **Arsitektur & Pengujian:**
  - Seluruh akses ke OS diabstraksikan melalui interface (`IRegistryAccessor`, `IServiceAccessor`, `IScheduledTaskAccessor`, `IProcessRunner`) di `WinSlim.Core` sehingga seluruh logika `TweakEngine` dan `BackupRestoreService` dapat diuji penuh secara aman lewat unit test tanpa menyentuh OS developer/CI.
