using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

public sealed record RestorePointResult(bool Succeeded, string Message);

// Layanan pembuatan Windows System Restore Point secara terkontrol
public sealed class WindowsRestorePointService
{
    private readonly IProcessRunner _processRunner;
    private readonly LogService _log;

    public WindowsRestorePointService(IProcessRunner processRunner, LogService log)
    {
        _processRunner = processRunner;
        _log = log;
    }

    public async Task<RestorePointResult> CreateRestorePointAsync(
        string? description = null,
        CancellationToken ct = default)
    {
        var rawLabel = string.IsNullOrWhiteSpace(description)
            ? $"WinSlim Checkpoint {DateTime.Now:yyyy-MM-dd HH:mm}"
            : description.Replace("\"", string.Empty).Trim();
        var escapedLabel = PowerShellHelper.EscapeSingleQuoted(rawLabel);

        // Windows memberlakukan batas frekuensi Restore Point sekali setiap 24 jam secara default
        var script =
            "$ErrorActionPreference = 'Stop'; " +
            "Enable-ComputerRestore -Drive $env:SystemDrive -ErrorAction SilentlyContinue; " +
            $"Checkpoint-Computer -Description '{escapedLabel}' -RestorePointType 'MODIFY_SETTINGS'";

        _log.Info("RestorePoint", $"Creating Windows System Restore Point '{rawLabel}'...");

        var result = await _processRunner
            .RunAsync("powershell.exe", PowerShellHelper.BuildArguments(script), TimeSpan.FromMinutes(2), ct)
            .ConfigureAwait(false);

        if (result.Succeeded)
        {
            _log.Success("RestorePoint", $"Windows System Restore Point '{rawLabel}' created.");
            return new RestorePointResult(true, $"Restore Point '{rawLabel}' created successfully.");
        }

        var detail = PowerShellHelper.ExtractError(result, string.Empty);
        if (detail.Contains("frequency", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("1440", StringComparison.OrdinalIgnoreCase)
            || detail.Contains("24 hour", StringComparison.OrdinalIgnoreCase))
        {
            var msg = "Windows limits System Restore Points to once every 24 hours by default.";
            _log.Warning("RestorePoint", msg);
            return new RestorePointResult(false, msg);
        }

        var err = string.IsNullOrWhiteSpace(detail) ? "Failed to create System Restore Point." : detail;
        _log.Error("RestorePoint", err);
        return new RestorePointResult(false, err);
    }
}
