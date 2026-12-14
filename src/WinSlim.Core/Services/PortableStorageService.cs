using System.Text.Json;
using System.Text.Json.Serialization;
using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Layanan penyimpanan portable untuk settings, window state, snapshot backup, dan preset JSON
public sealed class PortableStorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public PortablePaths Paths { get; }

    public PortableStorageService(PortablePaths paths)
    {
        Paths = paths;
        Paths.EnsureDirectories();
    }

    public AppSettings LoadSettings()
    {
        if (!File.Exists(Paths.SettingsFilePath))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(Paths.SettingsFilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        Paths.EnsureDirectories();
        WriteJsonAtomic(Paths.SettingsFilePath, settings);
    }

    public WindowStateData LoadWindowState()
    {
        if (!File.Exists(Paths.WindowStateFilePath))
        {
            return new WindowStateData();
        }

        try
        {
            var json = File.ReadAllText(Paths.WindowStateFilePath);
            return JsonSerializer.Deserialize<WindowStateData>(json, JsonOptions) ?? new WindowStateData();
        }
        catch
        {
            return new WindowStateData();
        }
    }

    public void SaveWindowState(WindowStateData state)
    {
        Paths.EnsureDirectories();
        WriteJsonAtomic(Paths.WindowStateFilePath, state);
    }

    // Validasi koordinat jendela agar tidak terbuka di luar batas monitor aktif (memperhitungkan DPI scaling)
    public static WindowStateData ValidateWindowBounds(
        WindowStateData state,
        IReadOnlyList<ScreenBoundsRect> screens,
        double minWidth = 960,
        double minHeight = 620)
    {
        var width = double.IsFinite(state.Width) && state.Width >= minWidth ? state.Width : 1280;
        var height = double.IsFinite(state.Height) && state.Height >= minHeight ? state.Height : 800;

        if (screens.Count == 0)
        {
            return new WindowStateData
            {
                X = state.X,
                Y = state.Y,
                Width = width,
                Height = height,
                IsMaximized = state.IsMaximized,
                HasCustomPosition = state.HasCustomPosition
            };
        }

        var primary = screens[0];
        var primaryScale = NormalizeScaling(primary.Scaling);
        var maxLogicalW = primary.Width / primaryScale;
        var maxLogicalH = primary.Height / primaryScale;

        if (!state.HasCustomPosition)
        {
            return BuildCenteredState(primary, primaryScale, width, height, maxLogicalW, maxLogicalH, state.IsMaximized);
        }

        // Pastikan area judul jendela (minimal 100x40 px fisik) beririsan dengan minimal satu monitor aktif
        const int minVisibleX = 100;
        const int minVisibleY = 40;
        var isVisible = screens.Any(s =>
        {
            var scale = NormalizeScaling(s.Scaling);
            var physW = (int)Math.Round(width * scale);
            var physH = (int)Math.Round(height * scale);
            var overlapLeft = Math.Max(state.X, s.X);
            var overlapTop = Math.Max(state.Y, s.Y);
            var overlapRight = Math.Min(state.X + physW, s.X + s.Width);
            var overlapBottom = Math.Min(state.Y + physH, s.Y + s.Height);
            return (overlapRight - overlapLeft) >= minVisibleX
                   && (overlapBottom - overlapTop) >= minVisibleY
                   && state.Y >= s.Y - 8;
        });

        if (isVisible)
        {
            return new WindowStateData
            {
                X = state.X,
                Y = state.Y,
                Width = width,
                Height = height,
                IsMaximized = state.IsMaximized,
                HasCustomPosition = true
            };
        }

        return BuildCenteredState(primary, primaryScale, width, height, maxLogicalW, maxLogicalH, state.IsMaximized);
    }

    private static WindowStateData BuildCenteredState(
        ScreenBoundsRect primary,
        double scale,
        double width,
        double height,
        double maxLogicalW,
        double maxLogicalH,
        bool isMaximized)
    {
        var clampedW = Math.Floor(Math.Min(width, maxLogicalW));
        var clampedH = Math.Floor(Math.Min(height, maxLogicalH));
        var physW = (int)Math.Round(clampedW * scale);
        var physH = (int)Math.Round(clampedH * scale);

        return new WindowStateData
        {
            X = primary.X + Math.Max(0, (primary.Width - physW) / 2),
            Y = primary.Y + Math.Max(0, (primary.Height - physH) / 2),
            Width = clampedW,
            Height = clampedH,
            IsMaximized = isMaximized,
            HasCustomPosition = false
        };
    }

    private static double NormalizeScaling(double scaling) =>
        double.IsFinite(scaling) && scaling > 0.25 ? scaling : 1.0;

    public string SaveSnapshot(BackupSnapshot snapshot, int maxRetention = 30)
    {
        Paths.EnsureDirectories();
        var safeId = SanitizeFileName(snapshot.Id);
        var filePath = Path.Combine(Paths.BackupsDirectory, $"{safeId}.json");
        WriteJsonAtomic(filePath, snapshot);
        PruneOldSnapshots(maxRetention);
        return filePath;
    }

    public IReadOnlyList<BackupSnapshot> ListSnapshots()
    {
        Paths.EnsureDirectories();
        var results = new List<BackupSnapshot>();

        foreach (var file in Directory.EnumerateFiles(Paths.BackupsDirectory, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var snapshot = JsonSerializer.Deserialize<BackupSnapshot>(json, JsonOptions);
                if (snapshot is not null)
                {
                    results.Add(snapshot);
                }
            }
            catch
            {
                // Lewati file snapshot yang rusak agar daftar tidak gagal dimuat
            }
        }

        return results.OrderByDescending(s => s.CreatedAtUtc).ToList();
    }

    public BackupSnapshot? LoadSnapshot(string snapshotId)
    {
        var safeId = SanitizeFileName(snapshotId);
        var filePath = Path.Combine(Paths.BackupsDirectory, $"{safeId}.json");
        if (!File.Exists(filePath))
        {
            return null;
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<BackupSnapshot>(json, JsonOptions);
    }

    public bool DeleteSnapshot(string snapshotId)
    {
        var safeId = SanitizeFileName(snapshotId);
        var filePath = Path.Combine(Paths.BackupsDirectory, $"{safeId}.json");
        if (!File.Exists(filePath))
        {
            return false;
        }

        File.Delete(filePath);
        return true;
    }

    public string ExportPreset(PresetProfile profile, string? targetFilePath = null)
    {
        Paths.EnsureDirectories();
        var path = string.IsNullOrWhiteSpace(targetFilePath)
            ? Path.Combine(Paths.ExportsDirectory, $"{SanitizeFileName(profile.Name)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json")
            : targetFilePath;

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        profile.ExportedAtUtc = DateTime.UtcNow;
        profile.AppVersion = AppMetadata.Version;
        WriteJsonAtomic(path, profile);
        return path;
    }

    public PresetProfile ImportPreset(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Preset profile file was not found.", filePath);
        }

        var json = File.ReadAllText(filePath);
        var profile = JsonSerializer.Deserialize<PresetProfile>(json, JsonOptions)
            ?? throw new InvalidDataException("Preset profile JSON is empty or invalid.");

        profile.TweakIds ??= [];
        return profile;
    }

    private void PruneOldSnapshots(int maxRetention)
    {
        if (maxRetention <= 0)
        {
            return;
        }

        var files = new DirectoryInfo(Paths.BackupsDirectory)
            .GetFiles("*.json")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ThenByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Skip(maxRetention)
            .ToList();

        foreach (var file in files)
        {
            try
            {
                file.Delete();
            }
            catch
            {
                // Abaikan jika file sedang terkunci
            }
        }
    }

    private static void WriteJsonAtomic<T>(string destinationPath, T data)
    {
        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, destinationPath, overwrite: true);
    }

    private static string SanitizeFileName(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(input.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? $"item-{DateTime.UtcNow:yyyyMMdd-HHmmss}" : cleaned;
    }
}
