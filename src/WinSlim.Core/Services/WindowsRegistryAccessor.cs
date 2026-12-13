using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;
using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Implementasi akses Windows Registry 64-bit native (HKLM dan HKCU)
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryAccessor : IRegistryAccessor
{
    public RegistryValueReadResult ReadValue(RegistryRootHive hive, string subKeyPath, string valueName)
    {
        using var root = OpenBaseKey(hive);
        using var key = root.OpenSubKey(subKeyPath, writable: false);
        if (key is null)
        {
            return new RegistryValueReadResult(false, RegistryDataKind.DWord, null);
        }

        var raw = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw is null)
        {
            return new RegistryValueReadResult(false, RegistryDataKind.DWord, null);
        }

        var kind = MapFromRegistryKind(key.GetValueKind(valueName));
        var strValue = Convert.ToString(raw, CultureInfo.InvariantCulture);
        return new RegistryValueReadResult(true, kind, strValue);
    }

    public void WriteValue(
        RegistryRootHive hive,
        string subKeyPath,
        string valueName,
        RegistryDataKind kind,
        string value)
    {
        using var root = OpenBaseKey(hive);
        using var key = root.CreateSubKey(subKeyPath, writable: true)
            ?? throw new InvalidOperationException($"Unable to open or create registry key: {hive}\\{subKeyPath}");

        object typedValue = kind switch
        {
            RegistryDataKind.DWord => unchecked((int)uint.Parse(value, CultureInfo.InvariantCulture)),
            RegistryDataKind.QWord => unchecked((long)ulong.Parse(value, CultureInfo.InvariantCulture)),
            RegistryDataKind.String => value,
            RegistryDataKind.ExpandString => value,
            _ => value
        };

        key.SetValue(valueName, typedValue, MapToRegistryKind(kind));
    }

    public void DeleteValue(RegistryRootHive hive, string subKeyPath, string valueName)
    {
        using var root = OpenBaseKey(hive);
        using var key = root.OpenSubKey(subKeyPath, writable: true);
        if (key is null)
        {
            return;
        }

        if (key.GetValue(valueName) is not null)
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }

    public void DeleteSubKeyTree(RegistryRootHive hive, string subKeyPath)
    {
        using var root = OpenBaseKey(hive);
        root.DeleteSubKeyTree(subKeyPath, throwOnMissingSubKey: false);
    }

    private static RegistryKey OpenBaseKey(RegistryRootHive hive) => hive switch
    {
        RegistryRootHive.LocalMachine => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
        RegistryRootHive.CurrentUser => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64),
        _ => throw new ArgumentOutOfRangeException(nameof(hive), hive, "Unsupported registry hive.")
    };

    private static RegistryValueKind MapToRegistryKind(RegistryDataKind kind) => kind switch
    {
        RegistryDataKind.DWord => RegistryValueKind.DWord,
        RegistryDataKind.QWord => RegistryValueKind.QWord,
        RegistryDataKind.String => RegistryValueKind.String,
        RegistryDataKind.ExpandString => RegistryValueKind.ExpandString,
        _ => RegistryValueKind.String
    };

    private static RegistryDataKind MapFromRegistryKind(RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.DWord => RegistryDataKind.DWord,
        RegistryValueKind.QWord => RegistryDataKind.QWord,
        RegistryValueKind.ExpandString => RegistryDataKind.ExpandString,
        _ => RegistryDataKind.String
    };
}
