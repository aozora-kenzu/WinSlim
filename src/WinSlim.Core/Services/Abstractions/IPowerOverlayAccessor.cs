namespace WinSlim.Core.Services.Abstractions;

// Konstanta GUID resmi Windows Power Mode Overlay (Settings -> Power & battery -> Power mode)
public static class PowerOverlayGuids
{
    public static readonly Guid DefaultBalanced = Guid.Empty;
    public static readonly Guid BetterBattery = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    public static readonly Guid BestPerformance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    public const string DefaultBalancedString = "00000000-0000-0000-0000-000000000000";
    public const string BestPerformanceString = "ded574b5-45a0-4f42-8737-46345c09c238";
}

// Abstraksi untuk mengatur Power Mode Overlay Windows (Default <-> Best Performance) secara aman di runtime & unit test
public interface IPowerOverlayAccessor
{
    Guid GetActiveOverlayScheme();
    void SetActiveOverlayScheme(Guid schemeGuid);
}
