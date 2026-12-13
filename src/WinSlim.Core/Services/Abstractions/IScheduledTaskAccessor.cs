namespace WinSlim.Core.Services.Abstractions;

public sealed record ScheduledTaskStateSnapshot(
    bool Exists,
    bool IsEnabled,
    string StateText);

// Abstraksi akses Windows Scheduled Tasks
public interface IScheduledTaskAccessor
{
    Task<ScheduledTaskStateSnapshot> GetTaskStateAsync(string taskPath, CancellationToken ct = default);
    Task SetTaskEnabledAsync(string taskPath, bool enabled, CancellationToken ct = default);
}
