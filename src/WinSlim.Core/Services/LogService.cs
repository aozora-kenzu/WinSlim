using System.Text.RegularExpressions;
using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Layanan pencatatan log real-time untuk panel Live Logs dan file log harian di data/logs/
public sealed partial class LogService
{
    private readonly PortablePaths _paths;
    private readonly object _sync = new();
    private readonly List<LogEntry> _entries = [];
    private const int MaxMemoryEntries = 1000;

    public event Action<LogEntry>? EntryAdded;

    public LogService(PortablePaths paths)
    {
        _paths = paths;
        _paths.EnsureDirectories();
    }

    public IReadOnlyList<LogEntry> GetSnapshot()
    {
        lock (_sync)
        {
            return [.. _entries];
        }
    }

    public void ClearMemory()
    {
        lock (_sync)
        {
            _entries.Clear();
        }
    }

    public void Debug(string source, string message) => Write(LogLevel.Debug, source, message);
    public void Info(string source, string message) => Write(LogLevel.Info, source, message);
    public void Success(string source, string message) => Write(LogLevel.Success, source, message);
    public void Warning(string source, string message) => Write(LogLevel.Warning, source, message);
    public void Error(string source, string message) => Write(LogLevel.Error, source, message);

    public void Write(LogLevel level, string source, string message)
    {
        var sanitized = NormalizeSingleLine(RedactSensitiveText(message));
        var entry = new LogEntry(DateTime.Now, level, source, sanitized);

        lock (_sync)
        {
            _entries.Add(entry);
            if (_entries.Count > MaxMemoryEntries)
            {
                _entries.RemoveAt(0);
            }

            try
            {
                if (!Directory.Exists(_paths.LogsDirectory))
                {
                    Directory.CreateDirectory(_paths.LogsDirectory);
                }

                var logFile = Path.Combine(_paths.LogsDirectory, $"winslim-{entry.TimestampLocal:yyyy-MM-dd}.log");
                File.AppendAllText(logFile, entry.FormattedLine + Environment.NewLine);
            }
            catch
            {
                // Jangan menggagalkan operasi utama bila penulisan file log terkunci
            }
        }

        EntryAdded?.Invoke(entry);
    }

    public void PruneOldLogs(int maxRetentionDays = 14)
    {
        if (maxRetentionDays <= 0 || !Directory.Exists(_paths.LogsDirectory))
        {
            return;
        }

        var cutoff = DateTime.UtcNow.AddDays(-maxRetentionDays);
        foreach (var file in Directory.EnumerateFiles(_paths.LogsDirectory, "winslim-*.log"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // Abaikan file yang sedang dipakai
            }
        }
    }

    // Redaksi otomatis path profil user agar nama akun Windows tidak bocor ke log
    public static string RedactSensitiveText(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var redacted = UserPathRegex().Replace(input, @"$1\Users\<user>");
        redacted = TokenPatternRegex().Replace(redacted, "$1=<redacted>");
        return redacted;
    }

    // Normalisasi pesan log menjadi satu baris rapi agar panel Live Logs dan file .log tidak terpecah
    public static string NormalizeSingleLine(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        return SingleLineWhitespaceRegex().Replace(input, " ").Trim();
    }

    [GeneratedRegex(@"([A-Za-z]:)\\Users\\[^\\/\s""']+", RegexOptions.IgnoreCase)]
    private static partial Regex UserPathRegex();

    [GeneratedRegex(@"(token|secret|apikey|password|authorization)\s*[:=]\s*(?:(?:Bearer|Basic|Token)\s+)?\S+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenPatternRegex();

    [GeneratedRegex(@"[\r\n\t ]+")]
    private static partial Regex SingleLineWhitespaceRegex();
}
