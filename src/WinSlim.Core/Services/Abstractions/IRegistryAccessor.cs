using WinSlim.Core.Models;

namespace WinSlim.Core.Services.Abstractions;

// Hasil pembacaan satu value Registry beserta status keberadaannya
public sealed record RegistryValueReadResult(
    bool Existed,
    RegistryDataKind ValueKind,
    string? Value);

// Abstraksi akses Windows Registry agar dapat diuji penuh secara unit test
public interface IRegistryAccessor
{
    RegistryValueReadResult ReadValue(RegistryRootHive hive, string subKeyPath, string valueName);
    void WriteValue(RegistryRootHive hive, string subKeyPath, string valueName, RegistryDataKind kind, string value);
    void DeleteValue(RegistryRootHive hive, string subKeyPath, string valueName);
    void DeleteSubKeyTree(RegistryRootHive hive, string subKeyPath);
}
