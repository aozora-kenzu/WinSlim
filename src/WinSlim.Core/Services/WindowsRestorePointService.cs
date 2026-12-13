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
        var safeLabel = string.IsNullOrWhiteSpace(description)
            ? $"WinSlim Checkpoint {DateTime.Now:yyyy-MM-dd HH:mm}"
            : description.Replace("'", string.Empty).Replace("\"", string.Empty).Trim();

        // Bypass cooldown 24 jam System Restore sementara bila user meminta checkpoint baru
        var script =
            "$ErrorActionPreference = 'Stop'; " +
            "Enable-ComputerRestore -Drive $env:SystemDrive -ErrorAction SilentlyContinue; " +
            $"Checkpoint-Computer -Description '{safeLabel}' -RestorePointType 'MODIFY_SETTINGS'";

        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        _log.Info("RestorePoint", $"Creating Windows System Restore Point '{safeLabel}'...");

        var result = await _processRunner
            .RunAsync("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}", TimeSpan.FromMinutes(2), ct)
            .ConfigureAwait(false);

        if (result.Succeeded)
        {
            _log.Success("RestorePoint", $"Windows System Restore Point '{safeLabel}' created.");
            return new RestorePointResult(true, $"Restore Point '{safeLabel}' created successfully.");
        }

        var detail = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
        if (detail.Contains("frequency", StringComparison.OrdinalIgnoreCase))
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
