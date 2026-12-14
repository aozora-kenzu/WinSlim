using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;
using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Layanan pembacaan metrik OS, CPU, RAM, status Administrator, dan kalkulasi skor optimasi
[SupportedOSPlatform("windows")]
public sealed class SystemInfoService
{
    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public SystemOverviewInfo CollectOverview(
        IReadOnlyList<TweakScanResult> scanResults,
        IReadOnlyList<BackupSnapshot> snapshots)
    {
        var (edition, displayVersion, build) = ReadWindowsVersionInfo();
        var (totalMb, availMb, usedPercent) = ReadMemoryStats();
        var cpuName = ReadCpuName();

        var totalTweaks = scanResults.Count;
        var applied = scanResults.Count(r => r.Status == TweakStatus.Applied);
        var partial = scanResults.Count(r => r.Status == TweakStatus.Partial);

        // Skor optimasi dihitung berbasis tweak Safe & Moderate yang berlaku pada sistem saat ini
        var recommendedPool = scanResults
            .Where(r => r.Definition.Risk != RiskLevel.Advanced && r.Status != TweakStatus.NotApplicable)
            .ToList();
        var score = 0;
        if (recommendedPool.Count > 0)
        {
            var points = recommendedPool.Sum(r => r.Status switch
            {
                TweakStatus.Applied => 1.0,
                TweakStatus.Partial => 0.5,
                _ => 0.0
            });
            score = (int)Math.Round((points / recommendedPool.Count) * 100.0);
        }

        return new SystemOverviewInfo
        {
            OsEdition = edition,
            OsDisplayVersion = displayVersion,
            OsBuild = build,
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
            IsAdministrator = IsRunningAsAdministrator(),
            CpuName = cpuName,
            LogicalProcessors = Environment.ProcessorCount,
            TotalMemoryMb = totalMb,
            AvailableMemoryMb = availMb,
            MemoryUsagePercent = Math.Round(usedPercent, 1),
            SystemUptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            AppliedTweaksCount = applied,
            PartialTweaksCount = partial,
            TotalTweaksCount = totalTweaks,
            OptimizationScore = Math.Clamp(score, 0, 100),
            LastBackupUtc = snapshots.Count > 0 ? snapshots.Max(s => s.CreatedAtUtc) : null,
            BackupCount = snapshots.Count
        };
    }

    private static (string Edition, string DisplayVersion, string Build) ReadWindowsVersionInfo()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", writable: false);

            if (key is null)
            {
                return ("Windows", string.Empty, Environment.OSVersion.Version.Build.ToString());
            }

            var productName = key.GetValue("ProductName")?.ToString() ?? "Windows";
            var displayVersion = key.GetValue("DisplayVersion")?.ToString()
                                 ?? key.GetValue("ReleaseId")?.ToString()
                                 ?? string.Empty;
            var currentBuild = key.GetValue("CurrentBuild")?.ToString()
                               ?? Environment.OSVersion.Version.Build.ToString();
            var ubr = key.GetValue("UBR")?.ToString();

            // Perbaiki label Windows 11 karena Registry ProductName pada build >= 22000 masih menyebut "Windows 10"
            if (int.TryParse(currentBuild, out var buildNum) && buildNum >= 22000)
            {
                productName = productName.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
            }

            var fullBuild = string.IsNullOrWhiteSpace(ubr) ? currentBuild : $"{currentBuild}.{ubr}";
            return (productName, displayVersion, fullBuild);
        }
        catch
        {
            return ("Windows", string.Empty, Environment.OSVersion.Version.Build.ToString());
        }
    }

    private static string ReadCpuName()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", writable: false);

            return key?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "Unknown Processor";
        }
        catch
        {
            return "Unknown Processor";
        }
    }

    private static (long TotalMb, long AvailMb, double UsagePercent) ReadMemoryStats()
    {
        var status = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status))
        {
            return (0, 0, 0);
        }

        var totalMb = (long)(status.ullTotalPhys / (1024 * 1024));
        var availMb = (long)(status.ullAvailPhys / (1024 * 1024));
        var usedPercent = status.ullTotalPhys > 0
            ? (double)(status.ullTotalPhys - status.ullAvailPhys) / status.ullTotalPhys * 100.0
            : 0.0;

        return (totalMb, availMb, usedPercent);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}
