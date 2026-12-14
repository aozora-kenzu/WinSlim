using System.Globalization;
using System.Runtime.Versioning;
using System.Text.Json;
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

        var regKind = key.GetValueKind(valueName);
        var kind = MapFromRegistryKind(regKind);
        var strValue = raw switch
        {
            int i => unchecked((uint)i).ToString(CultureInfo.InvariantCulture),
            long l => unchecked((ulong)l).ToString(CultureInfo.InvariantCulture),
            byte[] bytes => Convert.ToHexString(bytes),
            string[] lines => JsonSerializer.Serialize(lines),
            _ => Convert.ToString(raw, CultureInfo.InvariantCulture)
        };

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
            RegistryDataKind.DWord => ParseDWord(value),
            RegistryDataKind.QWord => ParseQWord(value),
            RegistryDataKind.Binary => string.IsNullOrWhiteSpace(value) ? Array.Empty<byte>() : Convert.FromHexString(value),
            RegistryDataKind.MultiString => string.IsNullOrWhiteSpace(value)
                ? Array.Empty<string>()
                : JsonSerializer.Deserialize<string[]>(value) ?? [],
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

        key.DeleteValue(valueName, throwOnMissingValue: false);
    }

    public void DeleteSubKeyTree(RegistryRootHive hive, string subKeyPath)
    {
        using var root = OpenBaseKey(hive);
        root.DeleteSubKeyTree(subKeyPath, throwOnMissingSubKey: false);
    }

    internal static int ParseDWord(string value)
    {
        if (uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unsignedVal))
        {
            return unchecked((int)unsignedVal);
        }

        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var signedVal))
        {
            return signedVal;
        }

        throw new FormatException($"Invalid REG_DWORD value: '{value}'.");
    }

    internal static long ParseQWord(string value)
    {
        if (ulong.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unsignedVal))
        {
            return unchecked((long)unsignedVal);
        }

        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var signedVal))
        {
            return signedVal;
        }

        throw new FormatException($"Invalid REG_QWORD value: '{value}'.");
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
        RegistryDataKind.Binary => RegistryValueKind.Binary,
        RegistryDataKind.MultiString => RegistryValueKind.MultiString,
        _ => RegistryValueKind.String
    };

    private static RegistryDataKind MapFromRegistryKind(RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.DWord => RegistryDataKind.DWord,
        RegistryValueKind.QWord => RegistryDataKind.QWord,
        RegistryValueKind.ExpandString => RegistryDataKind.ExpandString,
        RegistryValueKind.Binary => RegistryDataKind.Binary,
        RegistryValueKind.MultiString => RegistryDataKind.MultiString,
        _ => RegistryDataKind.String
    };
}
