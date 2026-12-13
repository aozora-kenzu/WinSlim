namespace WinSlim.Core.Services;

// Mengelola lokasi direktori portable data/ relatif terhadap direktori executable
public sealed class PortablePaths
{
    public string BaseDirectory { get; }
    public string DataDirectory { get; }
    public string BackupsDirectory { get; }
    public string ExportsDirectory { get; }
    public string LogsDirectory { get; }
    public string SettingsFilePath { get; }
    public string WindowStateFilePath { get; }

    public PortablePaths(string? baseDirectory = null)
    {
        BaseDirectory = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : Path.GetFullPath(baseDirectory);

        DataDirectory = Path.Combine(BaseDirectory, "data");
        BackupsDirectory = Path.Combine(DataDirectory, "backups");
        ExportsDirectory = Path.Combine(DataDirectory, "exports");
        LogsDirectory = Path.Combine(DataDirectory, "logs");
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
        WindowStateFilePath = Path.Combine(DataDirectory, "window-state.json");
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(ExportsDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
