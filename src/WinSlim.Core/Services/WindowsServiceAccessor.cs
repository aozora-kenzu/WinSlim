using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.ServiceProcess;
using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi akses Windows Service Control Manager (SCM) via Win32 advapi32.dll dan ServiceController
[SupportedOSPlatform("windows")]
public sealed class WindowsServiceAccessor : IServiceAccessor
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryConfig = 0x0001;
    private const uint ServiceChangeConfig = 0x0002;
    private const uint ServiceNoChange = 0xFFFFFFFF;
    private const uint ServiceAutoStart = 0x00000002;
    private const uint ServiceDemandStart = 0x00000003;
    private const uint ServiceDisabled = 0x00000004;
    private const uint ServiceConfigDelayedAutoStartInfo = 3;

    public ServiceStateSnapshot GetServiceState(string serviceName)
    {
        try
        {
            using var sc = new ServiceController(serviceName);
            var status = sc.Status;
            var displayName = sc.DisplayName;
            var startup = QueryStartupMode(serviceName);

            return new ServiceStateSnapshot(
                Exists: true,
                StartupMode: startup,
                IsRunning: status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending,
                StatusText: status.ToString(),
                DisplayName: displayName);
        }
        catch (InvalidOperationException)
        {
            return new ServiceStateSnapshot(
                Exists: false,
                StartupMode: ServiceStartupMode.NotInstalled,
                IsRunning: false,
                StatusText: "Not Installed",
                DisplayName: serviceName);
        }
    }

    public void SetStartupMode(string serviceName, ServiceStartupMode startupMode)
    {
        if (startupMode is ServiceStartupMode.Unknown or ServiceStartupMode.NotInstalled)
        {
            return;
        }

        var scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == nint.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to open Service Control Manager.");
        }

        try
        {
            var svc = OpenServiceW(scm, serviceName, ServiceChangeConfig | ServiceQueryConfig);
            if (svc == nint.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to open service '{serviceName}'.");
            }

            try
            {
                var startType = startupMode switch
                {
                    ServiceStartupMode.Automatic or ServiceStartupMode.AutomaticDelayed => ServiceAutoStart,
                    ServiceStartupMode.Manual => ServiceDemandStart,
                    ServiceStartupMode.Disabled => ServiceDisabled,
                    _ => ServiceNoChange
                };

                if (!ChangeServiceConfigW(
                    svc,
                    ServiceNoChange,
                    startType,
                    ServiceNoChange,
                    null,
                    null,
                    nint.Zero,
                    null,
                    null,
                    null,
                    null))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to update startup mode for '{serviceName}'.");
                }

                if (startupMode is ServiceStartupMode.Automatic or ServiceStartupMode.AutomaticDelayed)
                {
                    var delayedInfo = new ServiceDelayedAutoStartInfo
                    {
                        DelayedAutostart = startupMode == ServiceStartupMode.AutomaticDelayed
                    };
                    var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<ServiceDelayedAutoStartInfo>());
                    try
                    {
                        Marshal.StructureToPtr(delayedInfo, ptr, false);
                        if (!ChangeServiceConfig2W(svc, ServiceConfigDelayedAutoStartInfo, ptr))
                        {
                            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to update delayed auto-start for '{serviceName}'.");
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(ptr);
                    }
                }
            }
            finally
            {
                CloseServiceHandle(svc);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    public void StopService(string serviceName, TimeSpan timeout)
    {
        using var sc = new ServiceController(serviceName);
        if (sc.Status == ServiceControllerStatus.Stopped)
        {
            return;
        }

        if (sc.Status == ServiceControllerStatus.StopPending)
        {
            sc.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
            return;
        }

        if (sc.CanStop)
        {
            sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, timeout);
        }
    }

    public void StartService(string serviceName, TimeSpan timeout)
    {
        using var sc = new ServiceController(serviceName);
        if (sc.Status == ServiceControllerStatus.Running)
        {
            return;
        }

        if (sc.Status == ServiceControllerStatus.StartPending)
        {
            sc.WaitForStatus(ServiceControllerStatus.Running, timeout);
            return;
        }

        sc.Start();
        sc.WaitForStatus(ServiceControllerStatus.Running, timeout);
    }

    private static ServiceStartupMode QueryStartupMode(string serviceName)
    {
        var scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == nint.Zero)
        {
            return ServiceStartupMode.Unknown;
        }

        try
        {
            var svc = OpenServiceW(scm, serviceName, ServiceQueryConfig);
            if (svc == nint.Zero)
            {
                return ServiceStartupMode.Unknown;
            }

            try
            {
                QueryServiceConfigW(svc, nint.Zero, 0, out var bytesNeeded);
                if (bytesNeeded <= 0)
                {
                    return ServiceStartupMode.Unknown;
                }

                var buffer = Marshal.AllocHGlobal((int)bytesNeeded);
                try
                {
                    if (!QueryServiceConfigW(svc, buffer, bytesNeeded, out _))
                    {
                        return ServiceStartupMode.Unknown;
                    }

                    var cfg = Marshal.PtrToStructure<QueryServiceConfigStruct>(buffer);
                    if (cfg.StartType == ServiceAutoStart)
                    {
                        return IsDelayedAutoStart(svc)
                            ? ServiceStartupMode.AutomaticDelayed
                            : ServiceStartupMode.Automatic;
                    }

                    return cfg.StartType switch
                    {
                        ServiceDemandStart => ServiceStartupMode.Manual,
                        ServiceDisabled => ServiceStartupMode.Disabled,
                        _ => ServiceStartupMode.Unknown
                    };
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                CloseServiceHandle(svc);
            }
        }
        finally
        {
            CloseServiceHandle(scm);
        }
    }

    private static bool IsDelayedAutoStart(nint svc)
    {
        QueryServiceConfig2W(svc, ServiceConfigDelayedAutoStartInfo, nint.Zero, 0, out var needed);
        if (needed <= 0)
        {
            return false;
        }

        var buffer = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!QueryServiceConfig2W(svc, ServiceConfigDelayedAutoStartInfo, buffer, needed, out _))
            {
                return false;
            }

            var info = Marshal.PtrToStructure<ServiceDelayedAutoStartInfo>(buffer);
            return info.DelayedAutostart;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryServiceConfigStruct
    {
        public uint ServiceType;
        public uint StartType;
        public uint ErrorControl;
        public nint BinaryPathName;
        public nint LoadOrderGroup;
        public uint TagId;
        public nint Dependencies;
        public nint ServiceStartName;
        public nint DisplayName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceDelayedAutoStartInfo
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool DelayedAutostart;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenSCManagerW(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint OpenServiceW(nint scManager, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(nint handle);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceConfigW(nint service, nint serviceConfig, uint bufSize, out uint bytesNeeded);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceConfig2W(nint service, uint infoLevel, nint buffer, uint bufSize, out uint bytesNeeded);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChangeServiceConfigW(
        nint service,
        uint serviceType,
        uint startType,
        uint errorControl,
        string? binaryPathName,
        string? loadOrderGroup,
        nint tagId,
        string? dependencies,
        string? serviceStartName,
        string? password,
        string? displayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChangeServiceConfig2W(nint service, uint infoLevel, nint info);
}
