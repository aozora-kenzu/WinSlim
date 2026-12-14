using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian isolasi folder portable data/, persistensi settings/window-state, dan redaksi log
public sealed class PortableStorageTests
{
    [Fact]
    public void PortableStorage_ShouldPersistSettingsAndWindowStateInsideLocalDataFolder()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);

        Assert.True(Directory.Exists(paths.DataDirectory));
        Assert.True(Directory.Exists(paths.BackupsDirectory));
        Assert.True(Directory.Exists(paths.ExportsDirectory));
        Assert.True(Directory.Exists(paths.LogsDirectory));

        var settings = new AppSettings
        {
            AutoBackupBeforeApply = false,
            AllowAdvancedTweaks = true,
            LastActiveTab = "Tweaks"
        };
        storage.SaveSettings(settings);
        var loadedSettings = storage.LoadSettings();
        Assert.False(loadedSettings.AutoBackupBeforeApply);
        Assert.True(loadedSettings.AllowAdvancedTweaks);
        Assert.Equal("Tweaks", loadedSettings.LastActiveTab);

        var winState = new WindowStateData
        {
            X = 180,
            Y = 120,
            Width = 1400,
            Height = 860,
            IsMaximized = true,
            HasCustomPosition = true
        };
        storage.SaveWindowState(winState);
        var loadedWin = storage.LoadWindowState();
        Assert.Equal(180, loadedWin.X);
        Assert.Equal(120, loadedWin.Y);
        Assert.Equal(1400, loadedWin.Width);
        Assert.Equal(860, loadedWin.Height);
        Assert.True(loadedWin.IsMaximized);
        Assert.True(loadedWin.HasCustomPosition);
    }

    [Fact]
    public void ValidateWindowBounds_ShouldResetOffscreenWindowAndPreserveMaximizedState()
    {
        var screens = new[]
        {
            new ScreenBoundsRect(0, 0, 1920, 1080)
        };

        var offscreen = new WindowStateData
        {
            X = 3200,
            Y = 1500,
            Width = 1280,
            Height = 800,
            IsMaximized = true,
            HasCustomPosition = true
        };

        var validated = PortableStorageService.ValidateWindowBounds(offscreen, screens);
        Assert.InRange(validated.X, 0, 1920 - 100);
        Assert.InRange(validated.Y, 0, 1080 - 100);
        Assert.True(validated.IsMaximized);
        Assert.False(validated.HasCustomPosition);
    }

    [Fact]
    public void ValidateWindowBounds_ShouldAccountForDpiScalingWhenCenteringAndClamping()
    {
        // Laptop 1080p dengan scaling 125% (working area 1920x1032 fisik -> 1536x825.6 logical)
        var screen125 = new[] { new ScreenBoundsRect(0, 0, 1920, 1032, Scaling: 1.25) };
        var fresh = new WindowStateData();

        var centered125 = PortableStorageService.ValidateWindowBounds(fresh, screen125);
        Assert.Equal(1280, centered125.Width);
        Assert.Equal(800, centered125.Height);
        Assert.Equal(160, centered125.X); // (1920 - 1280*1.25) / 2 = 160
        Assert.Equal(16, centered125.Y);  // (1032 - 800*1.25) / 2 = 16
        Assert.False(centered125.HasCustomPosition);

        // Laptop 1080p dengan scaling 150% (working area 1920x1032 fisik -> 1280x688 logical)
        var screen150 = new[] { new ScreenBoundsRect(0, 0, 1920, 1032, Scaling: 1.5) };
        var centered150 = PortableStorageService.ValidateWindowBounds(fresh, screen150);
        Assert.Equal(1280, centered150.Width);
        Assert.Equal(688, centered150.Height);
        Assert.Equal(0, centered150.X);
        Assert.Equal(0, centered150.Y);
        Assert.False(centered150.HasCustomPosition);
    }

    [Fact]
    public void ValidateWindowBounds_ShouldAllowSecondMonitorCoordinates()
    {
        var screens = new[]
        {
            new ScreenBoundsRect(0, 0, 1920, 1080),
            new ScreenBoundsRect(1920, 0, 1920, 1080)
        };

        var secondMonitorState = new WindowStateData
        {
            X = 2100,
            Y = 100,
            Width = 1200,
            Height = 760,
            IsMaximized = false,
            HasCustomPosition = true
        };

        var validated = PortableStorageService.ValidateWindowBounds(secondMonitorState, screens);
        Assert.Equal(2100, validated.X);
        Assert.Equal(100, validated.Y);
    }

    [Fact]
    public void LogService_ShouldRedactUserProfilePathsAndTokens()
    {
        var input = @"Loaded C:\Users\Aozora\Desktop\profile.json with token=supersecret123";
        var redacted = LogService.RedactSensitiveText(input);

        Assert.DoesNotContain("Aozora", redacted);
        Assert.DoesNotContain("supersecret123", redacted);
        Assert.Contains(@"C:\Users\<user>", redacted);
        Assert.Contains("token=<redacted>", redacted);

        var authHeader = "Request failed Authorization: Bearer eyJsecret123.token.sig";
        var redactedAuth = LogService.RedactSensitiveText(authHeader);
        Assert.DoesNotContain("eyJsecret123", redactedAuth);
        Assert.Contains("Authorization=<redacted>", redactedAuth);
    }
}
