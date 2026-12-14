using System.Text;
using System.Text.Json;
using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Layanan inspeksi live, tuning ringan (CPU cap & cloud telemetry), Exclusions Manager,
// serta kontrol kebijakan Full Disable / Re-Enable Windows Defender secara deterministik
public sealed class WindowsDefenderService
{
    private readonly IProcessRunner _processRunner;
    private readonly IRegistryAccessor _registry;
    private readonly IServiceAccessor _services;
    private readonly TweakEngine _engine;
    private readonly LogService _log;

    public const string TuneTweakId = "defender-tune-lightweight";
    public const string DisablePolicyTweakId = "defender-disable-policy";

    public WindowsDefenderService(
        IProcessRunner processRunner,
        IRegistryAccessor registry,
        IServiceAccessor services,
        TweakEngine engine,
        LogService log)
    {
        _processRunner = processRunner;
        _registry = registry;
        _services = services;
        _engine = engine;
        _log = log;
    }

    public async Task<DefenderStatusInfo> GetStatusAsync(CancellationToken ct = default)
    {
        var info = new DefenderStatusInfo();

        // Cek status service WinDefend dan kebijakan Registry secara native
        var svcState = _services.GetServiceState("WinDefend");
        info.IsServiceInstalled = svcState.Exists;
        info.IsServiceRunning = svcState.Exists && svcState.IsRunning;

        var antiSpywarePolicy = _registry.ReadValue(
            RegistryRootHive.LocalMachine,
            @"SOFTWARE\Policies\Microsoft\Windows Defender",
            "DisableAntiSpyware");
        var realtimePolicy = _registry.ReadValue(
            RegistryRootHive.LocalMachine,
            @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection",
            "DisableRealtimeMonitoring");

        info.IsPolicyDisabled =
            (antiSpywarePolicy.Existed && antiSpywarePolicy.Value == "1") ||
            (realtimePolicy.Existed && realtimePolicy.Value == "1");

        const string script =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "$st = Get-MpComputerStatus; " +
            "$pr = Get-MpPreference; " +
            "if ($null -eq $st -and $null -eq $pr) { '{}' } else { " +
            "  [PSCustomObject]@{ " +
            "    Available = $true; " +
            "    RealTimeEnabled = [bool]($st.RealTimeProtectionEnabled); " +
            "    TamperProtected = [bool]($st.IsTamperProtected); " +
            "    AntivirusEnabled = [bool]($st.AntivirusEnabled); " +
            "    MapsReporting = if ($null -ne $pr.MAPSReporting) { [int]$pr.MAPSReporting } else { 0 }; " +
            "    ScanAvgCPULoadFactor = if ($null -ne $pr.ScanAvgCPULoadFactor) { [int]$pr.ScanAvgCPULoadFactor } else { 50 }; " +
            "    ExclusionPaths = @($pr.ExclusionPath | Where-Object { $_ }); " +
            "    ExclusionExtensions = @($pr.ExclusionExtension | Where-Object { $_ }); " +
            "    ExclusionProcesses = @($pr.ExclusionProcess | Where-Object { $_ }) " +
            "  } | ConvertTo-Json -Compress " +
            "}";

        var res = await RunPowerShellAsync(script, ct, TimeSpan.FromSeconds(30)).ConfigureAwait(false);

        if (res.Succeeded && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            ParseStatusJson(res.StandardOutput, info);
        }
        else if (!string.IsNullOrWhiteSpace(res.StandardError))
        {
            info.ErrorMessage = PowerShellHelper.CleanCliXml(res.StandardError);
        }

        info.StatusSummary = !svcState.Exists
            ? (info.IsPolicyDisabled ? "Not Installed (Policy Disabled)" : "Not Installed / Removed")
            : info.IsPolicyDisabled && !info.RealTimeProtectionEnabled
                ? "Disabled by Policy"
                : info.RealTimeProtectionEnabled
                    ? (info.TamperProtectionEnabled ? "Active (Tamper Protected)" : "Active (Editable)")
                    : (info.IsServiceRunning ? "Service Running (Real-Time OFF)" : "Stopped / Inactive");

        return info;
    }

    public async Task<DefenderOperationResult> SetScanCpuLimitAsync(int cpuPercent, CancellationToken ct = default)
    {
        var clamped = Math.Clamp(cpuPercent, 5, 50);
        var script = $"$ErrorActionPreference = 'Stop'; Set-MpPreference -ScanAvgCPULoadFactor {clamped}";
        var res = await RunPowerShellAsync(script, ct).ConfigureAwait(false);

        if (res.Succeeded)
        {
            _log.Success("Defender", $"Set Defender scan CPU load cap to {clamped}%.");
            return new DefenderOperationResult(true, $"Defender background scan CPU limit set to {clamped}%.");
        }

        var err = FormatMpError(res, "Failed to update Defender CPU load cap.");
        _log.Error("Defender", err);
        return new DefenderOperationResult(false, err);
    }

    public async Task<DefenderOperationResult> SetCloudTelemetryDisabledAsync(
        bool disable,
        bool createAutoBackup = true,
        CancellationToken ct = default)
    {
        var mapsVal = disable ? 0 : 2;
        var sampleVal = disable ? 2 : 1; // 2 = NeverSend, 1 = SendSafeSamples
        var script = $"$ErrorActionPreference = 'Stop'; Set-MpPreference -MAPSReporting {mapsVal} -SubmitSamplesConsent {sampleVal}";
        var res = await RunPowerShellAsync(script, ct).ConfigureAwait(false);

        var tuneTweak = TweakCatalog.GetDefenderTuneTweak();
        var batch = disable
            ? await _engine.ApplyTweaksAsync([tuneTweak], createAutoBackup, "Before Defender Cloud Telemetry Tune", ct).ConfigureAwait(false)
            : await _engine.RevertTweaksAsync([tuneTweak], ct).ConfigureAwait(false);

        if (res.Succeeded && batch.Succeeded)
        {
            var msg = disable
                ? "Disabled Defender Cloud Protection & Automatic Sample Submission."
                : "Restored Defender Cloud Protection & Sample Submission defaults.";
            _log.Success("Defender", msg);
            return new DefenderOperationResult(true, msg);
        }

        if (batch.Succeeded && !res.Succeeded)
        {
            var svcState = _services.GetServiceState("WinDefend");
            if (!svcState.Exists || !svcState.IsRunning)
            {
                var policyMsg = disable
                    ? "Applied Defender cloud telemetry Group Policy (live Set-MpPreference skipped because WinDefend service is inactive or not installed)."
                    : "Reverted Defender cloud telemetry Group Policy (live Set-MpPreference skipped because WinDefend service is inactive or not installed).";
                _log.Success("Defender", policyMsg);
                return new DefenderOperationResult(true, policyMsg);
            }

            var mpErr = FormatMpError(res, "Updated Defender Spynet policy, but Set-MpPreference reported an error (check Tamper Protection).");
            _log.Warning("Defender", mpErr);
            return new DefenderOperationResult(false, mpErr);
        }

        var batchErr = batch.Items.FirstOrDefault(i => !i.Succeeded)?.Message;
        var err = !res.Succeeded
            ? FormatMpError(res, "Updated Defender Spynet policy, but Set-MpPreference reported an error (check Tamper Protection).")
            : (batchErr ?? "Failed to update Defender Spynet policy.");
        _log.Warning("Defender", err);
        return new DefenderOperationResult(false, err);
    }

    public async Task<DefenderOperationResult> AddExclusionAsync(
        DefenderExclusionKind kind,
        string value,
        CancellationToken ct = default)
    {
        var clean = SanitizeExclusionValue(value);
        if (string.IsNullOrWhiteSpace(clean))
        {
            return new DefenderOperationResult(false, "Exclusion value cannot be empty.");
        }

        var paramName = GetExclusionParameter(kind);
        var script = $"$ErrorActionPreference = 'Stop'; Add-MpPreference -{paramName} '{clean}'";
        var res = await RunPowerShellAsync(script, ct).ConfigureAwait(false);

        if (res.Succeeded)
        {
            _log.Success("Defender", $"Added {kind} exclusion: {clean}");
            return new DefenderOperationResult(true, $"Added {kind} exclusion: {clean}");
        }

        var err = FormatMpError(res, $"Failed to add {kind} exclusion '{clean}'.");
        _log.Error("Defender", err);
        return new DefenderOperationResult(false, err);
    }

    public async Task<DefenderOperationResult> RemoveExclusionAsync(
        DefenderExclusionKind kind,
        string value,
        CancellationToken ct = default)
    {
        var clean = SanitizeExclusionValue(value);
        if (string.IsNullOrWhiteSpace(clean))
        {
            return new DefenderOperationResult(false, "Exclusion value cannot be empty.");
        }

        var paramName = GetExclusionParameter(kind);
        var script = $"$ErrorActionPreference = 'Stop'; Remove-MpPreference -{paramName} '{clean}'";
        var res = await RunPowerShellAsync(script, ct).ConfigureAwait(false);

        if (res.Succeeded)
        {
            _log.Info("Defender", $"Removed {kind} exclusion: {clean}");
            return new DefenderOperationResult(true, $"Removed {kind} exclusion: {clean}");
        }

        var err = FormatMpError(res, $"Failed to remove {kind} exclusion '{clean}'.");
        _log.Error("Defender", err);
        return new DefenderOperationResult(false, err);
    }

    public async Task<DefenderOperationResult> AddCommonDevExclusionsAsync(CancellationToken ct = default)
    {
        // Pengecualian umum untuk memangkas lag kompilasi .NET / Node / IDE (tanpa mengecualikan .dll secara global)
        const string script =
            "$ErrorActionPreference = 'Stop'; " +
            "Add-MpPreference -ExclusionExtension '.cs','.pdb','.obj','.nupkg'; " +
            "Add-MpPreference -ExclusionProcess 'dotnet.exe','msbuild.exe','node.exe','git.exe','devenv.exe'";

        var res = await RunPowerShellAsync(script, ct).ConfigureAwait(false);
        if (res.Succeeded)
        {
            _log.Success("Defender", "Added common developer extensions & toolchain process exclusions.");
            return new DefenderOperationResult(true, "Added common developer exclusions (.cs, .pdb, .obj, .nupkg, dotnet.exe, msbuild.exe, node.exe, git.exe, devenv.exe).");
        }

        var err = FormatMpError(res, "Failed to add developer exclusions.");
        _log.Error("Defender", err);
        return new DefenderOperationResult(false, err);
    }

    public async Task<DefenderOperationResult> DisableDefenderFullAsync(
        bool createAutoBackup = true,
        CancellationToken ct = default)
    {
        var status = await GetStatusAsync(ct).ConfigureAwait(false);
        if (status.TamperProtectionEnabled)
        {
            const string blockedMsg =
                "Tamper Protection is currently ON. Open Windows Security -> Virus & threat protection settings, turn OFF 'Tamper Protection', then click Disable again.";
            _log.Warning("Defender", blockedMsg);
            return new DefenderOperationResult(false, blockedMsg);
        }

        // Fail-closed: jika status live Defender gagal terbaca, periksa fallback Registry atau tolak secara aman
        if (!status.IsAvailable)
        {
            var tamperReg = _registry.ReadValue(
                RegistryRootHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows Defender\Features",
                "TamperProtection");
            if (tamperReg.Existed && string.Equals(tamperReg.Value, "5", StringComparison.OrdinalIgnoreCase))
            {
                const string blockedMsg =
                    "Tamper Protection is currently ON. Open Windows Security -> Virus & threat protection settings, turn OFF 'Tamper Protection', then click Disable again.";
                _log.Warning("Defender", blockedMsg);
                return new DefenderOperationResult(false, blockedMsg);
            }

            if (status.IsServiceRunning)
            {
                const string unverifiedMsg =
                    "Unable to verify live Tamper Protection status while WinDefend is running. Refresh Defender status or turn OFF Tamper Protection in Windows Security before disabling Defender.";
                _log.Warning("Defender", unverifiedMsg);
                return new DefenderOperationResult(false, unverifiedMsg);
            }
        }

        var tweak = TweakCatalog.GetDefenderDisablePolicyTweak();
        var batch = await _engine
            .ApplyTweaksAsync([tweak], createAutoBackup, "Before Full Disable Windows Defender", ct)
            .ConfigureAwait(false);

        // Terapkan juga langsung lewat Set-MpPreference agar efek real-time langsung aktif sebelum reboot
        const string mpScript =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "Set-MpPreference -DisableRealtimeMonitoring $true -DisableBehaviorMonitoring $true " +
            "-DisableIOAVProtection $true -DisableScriptScanning $true -MAPSReporting 0 -SubmitSamplesConsent 2";
        await RunPowerShellAsync(mpScript, ct).ConfigureAwait(false);

        if (batch.Succeeded)
        {
            const string okMsg = "Windows Defender policies, real-time monitoring, and scheduled tasks disabled. Reboot recommended for full effect.";
            _log.Success("Defender", okMsg);
            return new DefenderOperationResult(true, okMsg, RequiresReboot: true);
        }

        var failMsg = batch.Items.FirstOrDefault(i => !i.Succeeded)?.Message ?? "Failed to apply Defender disable policy.";
        _log.Error("Defender", failMsg);
        return new DefenderOperationResult(false, failMsg);
    }

    public async Task<DefenderOperationResult> EnableDefenderFullAsync(CancellationToken ct = default)
    {
        var disableTweak = TweakCatalog.GetDefenderDisablePolicyTweak();
        var tuneTweak = TweakCatalog.GetDefenderTuneTweak();

        var disableBatch = await _engine.RevertTweaksAsync([disableTweak], ct).ConfigureAwait(false);
        var tuneBatch = await _engine.RevertTweaksAsync([tuneTweak], ct).ConfigureAwait(false);

        const string mpScript =
            "$ErrorActionPreference = 'Stop'; " +
            "Set-MpPreference -DisableRealtimeMonitoring $false -DisableBehaviorMonitoring $false " +
            "-DisableIOAVProtection $false -DisableScriptScanning $false -MAPSReporting 2 -SubmitSamplesConsent 1 -ScanAvgCPULoadFactor 50";
        var mpRes = await RunPowerShellAsync(mpScript, ct).ConfigureAwait(false);

        if (disableBatch.Succeeded && tuneBatch.Succeeded && mpRes.Succeeded)
        {
            const string msg = "Windows Defender policies reverted and Real-Time Protection re-enabled. Reboot recommended.";
            _log.Success("Defender", msg);
            return new DefenderOperationResult(true, msg, RequiresReboot: true);
        }

        if (disableBatch.Succeeded && tuneBatch.Succeeded && !mpRes.Succeeded)
        {
            var svcState = _services.GetServiceState("WinDefend");
            var formatted = FormatMpError(mpRes, "Defender policies reverted, but Set-MpPreference failed to re-enable Real-Time Protection.");
            if (!svcState.Exists && formatted.Contains("not installed", StringComparison.OrdinalIgnoreCase))
            {
                const string notInstalledMsg = "Defender policies and scheduled tasks were reverted, but Windows Defender service (WinDefend) is not installed on this system.";
                _log.Warning("Defender", notInstalledMsg);
                return new DefenderOperationResult(false, notInstalledMsg, RequiresReboot: true);
            }

            _log.Warning("Defender", formatted);
            return new DefenderOperationResult(false, formatted, RequiresReboot: true);
        }

        var err = !disableBatch.Succeeded
            ? (disableBatch.Items.FirstOrDefault(i => !i.Succeeded)?.Message ?? "Failed to revert Defender disable policies.")
            : (tuneBatch.Items.FirstOrDefault(i => !i.Succeeded)?.Message ?? "Failed to revert Defender cloud telemetry policy.");
        _log.Warning("Defender", err);
        return new DefenderOperationResult(false, err, RequiresReboot: true);
    }

    private Task<ProcessExecutionResult> RunPowerShellAsync(string script, CancellationToken ct, TimeSpan? timeout = null) =>
        _processRunner.RunAsync(
            "powershell.exe",
            PowerShellHelper.BuildArguments(script),
            timeout ?? TimeSpan.FromSeconds(45),
            ct);

    private static string GetExclusionParameter(DefenderExclusionKind kind) => kind switch
    {
        DefenderExclusionKind.Path => "ExclusionPath",
        DefenderExclusionKind.Extension => "ExclusionExtension",
        DefenderExclusionKind.Process => "ExclusionProcess",
        _ => "ExclusionPath"
    };

    private static string SanitizeExclusionValue(string raw)
    {
        var trimmed = raw.Trim().Trim('"').Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? string.Empty : PowerShellHelper.EscapeSingleQuoted(trimmed);
    }

    private string FormatMpError(ProcessExecutionResult res, string fallback)
    {
        var cleaned = PowerShellHelper.ExtractError(res, string.Empty);
        var combined = $"{cleaned} {res.StandardError}";
        var isMpUnavailableSignature =
            combined.Contains("Invalid class", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("0x80041010", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("0x80070422", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("0x800106ba", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("MSFT_MpPreference", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("not recognized", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("service cannot be started", StringComparison.OrdinalIgnoreCase);

        if (isMpUnavailableSignature)
        {
            var svcState = _services.GetServiceState("WinDefend");
            if (!svcState.Exists)
            {
                return "Windows Defender service (WinDefend) is not installed on this system. Live Defender preferences and exclusions cannot be modified.";
            }

            if (!svcState.IsRunning)
            {
                return "Windows Defender service (WinDefend) is currently stopped or disabled by policy. Re-enable Defender (and reboot if needed) before modifying CPU cap or exclusions.";
            }
        }

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    private static void ParseStatusJson(string json, DefenderStatusInfo target)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            target.IsAvailable = root.TryGetProperty("Available", out var avail) && avail.ValueKind == JsonValueKind.True;
            target.RealTimeProtectionEnabled = root.TryGetProperty("RealTimeEnabled", out var rt) && rt.ValueKind == JsonValueKind.True;
            target.TamperProtectionEnabled = root.TryGetProperty("TamperProtected", out var tp) && tp.ValueKind == JsonValueKind.True;
            target.CloudProtectionEnabled = root.TryGetProperty("MapsReporting", out var maps) && maps.ValueKind == JsonValueKind.Number && maps.GetInt32() > 0;
            if (root.TryGetProperty("ScanAvgCPULoadFactor", out var cpu) && cpu.ValueKind == JsonValueKind.Number)
            {
                target.ScanAvgCpuLoadFactor = cpu.GetInt32();
            }

            target.ExclusionPaths = ReadStringList(root, "ExclusionPaths");
            target.ExclusionExtensions = ReadStringList(root, "ExclusionExtensions");
            target.ExclusionProcesses = ReadStringList(root, "ExclusionProcesses");
        }
        catch (Exception ex)
        {
            target.ErrorMessage = $"Failed to parse Defender status JSON: {ex.Message}";
        }
    }

    private static List<string> ReadStringList(JsonElement root, string propertyName)
    {
        var list = new List<string>();
        if (!root.TryGetProperty(propertyName, out var prop))
        {
            return list;
        }

        if (prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    list.Add(s);
                }
            }
        }
        else if (prop.ValueKind == JsonValueKind.String)
        {
            var s = prop.GetString();
            if (!string.IsNullOrWhiteSpace(s))
            {
                list.Add(s);
            }
        }

        return list;
    }
}
