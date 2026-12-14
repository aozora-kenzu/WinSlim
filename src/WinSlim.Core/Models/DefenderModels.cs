namespace WinSlim.Core.Models;

public enum DefenderExclusionKind
{
    Path,
    Extension,
    Process
}

public sealed class DefenderExclusionEntry
{
    public DefenderExclusionKind Kind { get; init; }
    public string Value { get; init; } = string.Empty;
    public string KindLabel => Kind.ToString().ToUpperInvariant();
}

// Status live Windows Defender hasil inspeksi Get-MpComputerStatus, Get-MpPreference, dan Registry Policy
public sealed class DefenderStatusInfo
{
    public bool IsAvailable { get; set; }
    public bool IsServiceInstalled { get; set; }
    public bool IsServiceRunning { get; set; }
    public bool RealTimeProtectionEnabled { get; set; }
    public bool TamperProtectionEnabled { get; set; }
    public bool CloudProtectionEnabled { get; set; }
    public int ScanAvgCpuLoadFactor { get; set; } = 50;
    public bool IsPolicyDisabled { get; set; }
    public List<string> ExclusionPaths { get; set; } = [];
    public List<string> ExclusionExtensions { get; set; } = [];
    public List<string> ExclusionProcesses { get; set; } = [];
    public string StatusSummary { get; set; } = "Not scanned";
    public string ErrorMessage { get; set; } = string.Empty;
}

public sealed record DefenderOperationResult(
    bool Succeeded,
    string Message,
    bool RequiresReboot = false);
