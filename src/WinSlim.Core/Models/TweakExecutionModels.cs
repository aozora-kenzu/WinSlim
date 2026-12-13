namespace WinSlim.Core.Models;

// Hasil pemindaian status satu tweak terhadap state Windows saat ini
public sealed class TweakScanResult
{
    public required TweakDefinition Definition { get; init; }
    public TweakStatus Status { get; init; }
    public int MatchedOperations { get; init; }
    public int TotalOperations { get; init; }
    public string StatusDetail { get; init; } = string.Empty;
}

// Satu baris perubahan yang akan terjadi pada Dry-Run Preview
public sealed class DryRunChangeItem
{
    public string TweakId { get; init; } = string.Empty;
    public string TweakName { get; init; } = string.Empty;
    public RiskLevel Risk { get; init; }
    public TweakOperationKind OperationKind { get; init; }
    public string Target { get; init; } = string.Empty;
    public string CurrentValue { get; init; } = string.Empty;
    public string PlannedValue { get; init; } = string.Empty;
    public bool WillChange { get; init; }
}

// Ringkasan Dry-Run Preview sebelum eksekusi Apply atau Revert
public sealed class DryRunPreview
{
    public string ActionTitle { get; init; } = string.Empty;
    public bool IsRevert { get; init; }
    public bool RequiresReboot { get; init; }
    public bool RequiresExplorerRestart { get; init; }
    public bool ContainsAdvancedTweaks { get; init; }
    public IReadOnlyList<DryRunChangeItem> Changes { get; init; } = [];
    public int PendingChangesCount => Changes.Count(c => c.WillChange);
}

public sealed class TweakItemExecutionResult
{
    public string TweakId { get; init; } = string.Empty;
    public string TweakName { get; init; } = string.Empty;
    public bool Succeeded { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class TweakBatchResult
{
    public bool Succeeded => FailedCount == 0;
    public int SucceededCount => Items.Count(i => i.Succeeded);
    public int FailedCount => Items.Count(i => !i.Succeeded);
    public string? BackupSnapshotId { get; init; }
    public bool RequiresReboot { get; init; }
    public bool RequiresExplorerRestart { get; init; }
    public IReadOnlyList<TweakItemExecutionResult> Items { get; init; } = [];
}

public sealed class SnapshotRestoreResult
{
    public string SnapshotId { get; init; } = string.Empty;
    public bool Succeeded => FailedCount == 0;
    public int RestoredCount { get; init; }
    public int FailedCount { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
}

public sealed class UpdateCheckResult
{
    public bool Succeeded { get; init; }
    public bool HasUpdate { get; init; }
    public string CurrentVersion { get; init; } = AppMetadata.Version;
    public string LatestVersion { get; init; } = AppMetadata.Version;
    public string ReleaseUrl { get; init; } = string.Empty;
    public string ReleaseNotes { get; init; } = string.Empty;
    public string ErrorMessage { get; init; } = string.Empty;
}
