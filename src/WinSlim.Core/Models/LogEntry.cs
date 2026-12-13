namespace WinSlim.Core.Models;

public enum LogLevel
{
    Debug,
    Info,
    Success,
    Warning,
    Error
}

// Entri log aktivitas real-time untuk panel Live Logs dan file log harian
public sealed record LogEntry(
    DateTime TimestampLocal,
    LogLevel Level,
    string Source,
    string Message)
{
    public string FormattedLine =>
        $"[{TimestampLocal:HH:mm:ss}] [{Level.ToString().ToUpperInvariant()}] [{Source}] {Message}";
}
