using System.Globalization;
using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Tests;

// Implementasi fake in-memory untuk pengujian unit yang 100% terisolasi dari OS Windows
internal sealed class InMemoryRegistryAccessor : IRegistryAccessor
{
    private readonly Dictionary<string, (RegistryDataKind Kind, string Value)> _store =
        new(StringComparer.OrdinalIgnoreCase);

    private static string KeyOf(RegistryRootHive hive, string subKey, string valueName) =>
        $"{hive}|{subKey}|{valueName}";

    public void Seed(RegistryRootHive hive, string subKey, string valueName, RegistryDataKind kind, string value)
    {
        _store[KeyOf(hive, subKey, valueName)] = (kind, NormalizeValue(kind, value));
    }

    public bool Contains(RegistryRootHive hive, string subKey, string valueName) =>
        _store.ContainsKey(KeyOf(hive, subKey, valueName));

    public RegistryValueReadResult ReadValue(RegistryRootHive hive, string subKeyPath, string valueName)
    {
        if (_store.TryGetValue(KeyOf(hive, subKeyPath, valueName), out var entry))
        {
            return new RegistryValueReadResult(true, entry.Kind, entry.Value);
        }

        return new RegistryValueReadResult(false, RegistryDataKind.DWord, null);
    }

    public void WriteValue(RegistryRootHive hive, string subKeyPath, string valueName, RegistryDataKind kind, string value)
    {
        _store[KeyOf(hive, subKeyPath, valueName)] = (kind, NormalizeValue(kind, value));
    }

    private static string NormalizeValue(RegistryDataKind kind, string value) => kind switch
    {
        RegistryDataKind.DWord => unchecked((uint)WindowsRegistryAccessor.ParseDWord(value)).ToString(CultureInfo.InvariantCulture),
        RegistryDataKind.QWord => unchecked((ulong)WindowsRegistryAccessor.ParseQWord(value)).ToString(CultureInfo.InvariantCulture),
        _ => value
    };

    public void DeleteValue(RegistryRootHive hive, string subKeyPath, string valueName)
    {
        _store.Remove(KeyOf(hive, subKeyPath, valueName));
    }

    public void DeleteSubKeyTree(RegistryRootHive hive, string subKeyPath)
    {
        var prefix = $"{hive}|{subKeyPath}";
        var keysToRemove = _store.Keys
            .Where(k => k.StartsWith(prefix + "|", StringComparison.OrdinalIgnoreCase)
                        || k.StartsWith(prefix + "\\", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var key in keysToRemove)
        {
            _store.Remove(key);
        }
    }
}

internal sealed class InMemoryServiceAccessor : IServiceAccessor
{
    private sealed class Entry
    {
        public ServiceStartupMode StartupMode { get; set; }
        public bool IsRunning { get; set; }
        public string DisplayName { get; set; } = string.Empty;
    }

    private readonly Dictionary<string, Entry> _services = new(StringComparer.OrdinalIgnoreCase);

    public void Seed(string serviceName, ServiceStartupMode startupMode, bool isRunning, string? displayName = null)
    {
        _services[serviceName] = new Entry
        {
            StartupMode = startupMode,
            IsRunning = isRunning,
            DisplayName = displayName ?? serviceName
        };
    }

    public ServiceStateSnapshot GetServiceState(string serviceName)
    {
        if (_services.TryGetValue(serviceName, out var entry))
        {
            return new ServiceStateSnapshot(
                true,
                entry.StartupMode,
                entry.IsRunning,
                entry.IsRunning ? "Running" : "Stopped",
                entry.DisplayName);
        }

        return new ServiceStateSnapshot(false, ServiceStartupMode.NotInstalled, false, "Not Installed", serviceName);
    }

    public void SetStartupMode(string serviceName, ServiceStartupMode startupMode)
    {
        if (_services.TryGetValue(serviceName, out var entry))
        {
            entry.StartupMode = startupMode;
        }
    }

    public void StopService(string serviceName, TimeSpan timeout)
    {
        if (_services.TryGetValue(serviceName, out var entry))
        {
            entry.IsRunning = false;
        }
    }

    public void StartService(string serviceName, TimeSpan timeout)
    {
        if (_services.TryGetValue(serviceName, out var entry))
        {
            entry.IsRunning = true;
        }
    }
}

internal sealed class InMemoryScheduledTaskAccessor : IScheduledTaskAccessor
{
    private readonly Dictionary<string, bool> _tasks = new(StringComparer.OrdinalIgnoreCase);

    public void Seed(string taskPath, bool enabled)
    {
        _tasks[taskPath] = enabled;
    }

    public Task<ScheduledTaskStateSnapshot> GetTaskStateAsync(string taskPath, CancellationToken ct = default)
    {
        if (_tasks.TryGetValue(taskPath, out var enabled))
        {
            return Task.FromResult(new ScheduledTaskStateSnapshot(true, enabled, enabled ? "Ready" : "Disabled"));
        }

        return Task.FromResult(new ScheduledTaskStateSnapshot(false, false, "Not Found"));
    }

    public Task SetTaskEnabledAsync(string taskPath, bool enabled, CancellationToken ct = default)
    {
        if (_tasks.ContainsKey(taskPath))
        {
            _tasks[taskPath] = enabled;
        }

        return Task.CompletedTask;
    }
}

internal sealed class FakeProcessRunner : IProcessRunner
{
    public string ActivePowerSchemeGuid { get; set; } = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public List<(string FileName, string Arguments)> Invocations { get; } = [];

    public Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        Invocations.Add((fileName, arguments));

        if (fileName.Equals("powercfg.exe", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Contains("/GETACTIVESCHEME", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new ProcessExecutionResult(
                    0,
                    $"Power Scheme GUID: {ActivePowerSchemeGuid}  (Balanced)",
                    string.Empty,
                    false));
            }

            if (arguments.StartsWith("/SETACTIVE ", StringComparison.OrdinalIgnoreCase))
            {
                ActivePowerSchemeGuid = arguments["/SETACTIVE ".Length..].Trim();
                return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
            }
        }

        return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
    }
}

internal sealed class InMemoryPowerOverlayAccessor : IPowerOverlayAccessor
{
    public Guid ActiveOverlay { get; set; } = PowerOverlayGuids.DefaultBalanced;
    public List<Guid> SetHistory { get; } = [];

    public Guid GetActiveOverlayScheme() => ActiveOverlay;

    public void SetActiveOverlayScheme(Guid schemeGuid)
    {
        ActiveOverlay = schemeGuid;
        SetHistory.Add(schemeGuid);
    }
}

internal sealed class TempDirectoryScope : IDisposable
{
    public string Path { get; }

    public TempDirectoryScope()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"winslim-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch
        {
            // Abaikan error pembersihan direktori temp
        }
    }
}
