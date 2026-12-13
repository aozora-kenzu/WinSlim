namespace WinSlim.Core.Models;

public enum PersonalizeGroup
{
    ThemeAndVisuals,
    TaskbarAndStart,
    ExplorerAndContextMenu,
    UsabilityAndQol
}

// Satu operasi Registry di balik sebuah toggle Personalize
public sealed class PersonalizeRegistryEntry
{
    public required RegistryRootHive Hive { get; init; }
    public required string SubKeyPath { get; init; }
    public required string ValueName { get; init; }
    public RegistryDataKind ValueKind { get; init; } = RegistryDataKind.DWord;
    public required string EnabledValue { get; init; }
    public string? DisabledValue { get; init; }
    public bool DeleteValueWhenDisabled { get; init; }
    public string? DeleteSubKeyTreeWhenDisabled { get; init; }
}

// Definisi satu toggle instan di halaman Personalize
public sealed class PersonalizeOptionDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required PersonalizeGroup Group { get; init; }
    public bool RequiresExplorerRestart { get; init; }
    public bool RequiresReboot { get; init; }
    public required IReadOnlyList<PersonalizeRegistryEntry> Entries { get; init; }

    public string GroupDisplayName => Group switch
    {
        PersonalizeGroup.ThemeAndVisuals => "Theme & Visuals",
        PersonalizeGroup.TaskbarAndStart => "Taskbar & Start Menu",
        PersonalizeGroup.ExplorerAndContextMenu => "File Explorer & Context Menu",
        PersonalizeGroup.UsabilityAndQol => "Usability & Quality-of-Life",
        _ => Group.ToString()
    };

    public string ApplyHint => RequiresReboot
        ? "REBOOT"
        : RequiresExplorerRestart
            ? "EXPLORER"
            : "INSTANT";
}

// Hasil pembacaan state live satu toggle Personalize
public sealed record PersonalizeOptionState(
    PersonalizeOptionDefinition Definition,
    bool IsEnabled);

public sealed record PersonalizeChangeResult(
    bool Succeeded,
    string Message,
    bool RequiresExplorerRestart = false,
    bool RequiresReboot = false);
