using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi akses Windows Scheduled Tasks melalui schtasks.exe bawaan Windows
public sealed class WindowsScheduledTaskAccessor : IScheduledTaskAccessor
{
    private readonly IProcessRunner _processRunner;

    public WindowsScheduledTaskAccessor(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public async Task<ScheduledTaskStateSnapshot> GetTaskStateAsync(string taskPath, CancellationToken ct = default)
    {
        var result = await _processRunner
            .RunAsync("schtasks.exe", $"/Query /TN \"{taskPath}\" /FO LIST", TimeSpan.FromSeconds(15), ct)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return new ScheduledTaskStateSnapshot(false, false, "Not Found");
        }

        // Parsing baris Status / Scheduled Task State secara independen dari bahasa minor
        var lines = result.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var sep = line.IndexOf(':');
            if (sep <= 0)
            {
                continue;
            }

            var key = line[..sep].Trim();
            var value = line[(sep + 1)..].Trim();

            if (key.Equals("Status", StringComparison.OrdinalIgnoreCase))
            {
                var disabled = value.Contains("Disabled", StringComparison.OrdinalIgnoreCase);
                return new ScheduledTaskStateSnapshot(true, !disabled, value);
            }
        }

        return new ScheduledTaskStateSnapshot(true, true, "Ready");
    }

    public async Task SetTaskEnabledAsync(string taskPath, bool enabled, CancellationToken ct = default)
    {
        var flag = enabled ? "/ENABLE" : "/DISABLE";
        var result = await _processRunner
            .RunAsync("schtasks.exe", $"/Change /TN \"{taskPath}\" {flag}", TimeSpan.FromSeconds(20), ct)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            var err = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            throw new InvalidOperationException($"Failed to update scheduled task '{taskPath}': {err}");
        }
    }
}
