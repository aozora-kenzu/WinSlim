using WinSlim.Core.Models;

namespace WinSlim.Core.Services.Abstractions;

public sealed record ServiceStateSnapshot(
    bool Exists,
    ServiceStartupMode StartupMode,
    bool IsRunning,
    string StatusText,
    string DisplayName);

// Abstraksi akses Windows Service Control Manager (SCM)
public interface IServiceAccessor
{
    ServiceStateSnapshot GetServiceState(string serviceName);
    void SetStartupMode(string serviceName, ServiceStartupMode startupMode);
    void StopService(string serviceName, TimeSpan timeout);
    void StartService(string serviceName, TimeSpan timeout);
}
