using System.Xml.Linq;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi akses Windows Scheduled Tasks melalui schtasks.exe dengan parsing XML independen bahasa OS
public sealed class WindowsScheduledTaskAccessor : IScheduledTaskAccessor
{
    private readonly IProcessRunner _processRunner;

    public WindowsScheduledTaskAccessor(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public async Task<ScheduledTaskStateSnapshot> GetTaskStateAsync(string taskPath, CancellationToken ct = default)
    {
        if (!IsValidTaskPath(taskPath))
        {
            return new ScheduledTaskStateSnapshot(false, false, "Not Found");
        }

        var result = await _processRunner
            .RunAsync("schtasks.exe", $"/Query /TN \"{taskPath}\" /XML", TimeSpan.FromSeconds(15), ct)
            .ConfigureAwait(false);

        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return new ScheduledTaskStateSnapshot(false, false, "Not Found");
        }

        try
        {
            var doc = XDocument.Parse(result.StandardOutput);
            var settingsEl = doc.Root?.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals("Settings", StringComparison.OrdinalIgnoreCase));
            var enabledEl = settingsEl?.Elements()
                .FirstOrDefault(e => e.Name.LocalName.Equals("Enabled", StringComparison.OrdinalIgnoreCase));

            // Pada skema XML Task Scheduler, <Enabled> default-nya true bila elemen tidak ditulis eksplisit
            var isEnabled = !string.Equals(enabledEl?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
            return new ScheduledTaskStateSnapshot(true, isEnabled, isEnabled ? "Ready" : "Disabled");
        }
        catch
        {
            return new ScheduledTaskStateSnapshot(true, true, "Ready");
        }
    }

    public async Task SetTaskEnabledAsync(string taskPath, bool enabled, CancellationToken ct = default)
    {
        if (!IsValidTaskPath(taskPath))
        {
            throw new ArgumentException("Invalid scheduled task path.", nameof(taskPath));
        }

        var flag = enabled ? "/ENABLE" : "/DISABLE";
        var result = await _processRunner
            .RunAsync("schtasks.exe", $"/Change /TN \"{taskPath}\" {flag}", TimeSpan.FromSeconds(20), ct)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            var rawErr = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            var err = PowerShellHelper.CleanConsoleOutput(rawErr);
            throw new InvalidOperationException($"Failed to update scheduled task '{taskPath}': {err}");
        }
    }

    private static bool IsValidTaskPath(string? taskPath) =>
        !string.IsNullOrWhiteSpace(taskPath)
        && !taskPath.Contains('"')
        && !taskPath.Contains('\r')
        && !taskPath.Contains('\n')
        && !taskPath.Contains('\0');
}
