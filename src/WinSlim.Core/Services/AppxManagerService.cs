using System.Text;
using System.Text.Json;
using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

public sealed record AppxOperationResult(
    string PackageName,
    bool Succeeded,
    string Message);

// Layanan pemindaian, klasifikasi proteksi, penghapusan, dan reinstall paket UWP/Provisioned Appx
public sealed class AppxManagerService
{
    private readonly IProcessRunner _processRunner;
    private readonly LogService _log;
    private readonly IRegistryAccessor? _registry;

    // Allowlist paket sistem kritis sesuai AGENTS.md yang tidak boleh dihapus secara batch
    private static readonly string[] ProtectedExactNames =
    [
        "Microsoft.WindowsStore",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.WindowsTerminal",
        "Microsoft.SecHealthUI",
        "Microsoft.StorePurchaseApp",
        "Microsoft.VP9VideoExtensions",
        "Microsoft.WebMediaExtensions",
        "Microsoft.HEIFImageExtension",
        "Microsoft.WebpImageExtension",
        "Microsoft.Windows.ShellExperienceHost",
        "Microsoft.Windows.StartMenuExperienceHost",
        "Microsoft.Windows.Search",
        "Microsoft.Windows.CloudExperienceHost",
        "Microsoft.AAD.BrokerPlugin",
        "Microsoft.AccountsControl",
        "Microsoft.LockApp",
        "Microsoft.BioEnrollment",
        "Microsoft.CredDialogHost",
        "Windows.CBSPreview",
        "windows.immersivecontrolpanel"
    ];

    private static readonly string[] ProtectedPrefixes =
    [
        "Microsoft.VCLibs",
        "Microsoft.UI.Xaml",
        "Microsoft.NET.Native",
        "Microsoft.WindowsAppRuntime",
        "Microsoft.Services.Store",
        "Microsoft.DirectX",
        "MicrosoftWindows.Client."
    ];

    private static readonly Dictionary<string, (string DisplayName, string Category, string? WingetId)> KnownBloatware =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.BingNews"] = ("Microsoft News", "News & Feeds", "9WZDNCRFHVFW"),
            ["Microsoft.BingWeather"] = ("MSN Weather", "News & Feeds", "9WZDNCRFJ3Q2"),
            ["Microsoft.BingSearch"] = ("Microsoft Bing Search", "News & Feeds", null),
            ["Microsoft.GetHelp"] = ("Get Help", "Microsoft Utilities", "9PKDZBMV1H3T"),
            ["Microsoft.Getstarted"] = ("Microsoft Tips", "Microsoft Utilities", null),
            ["Microsoft.Microsoft3DViewer"] = ("3D Viewer", "Creative", "9NBLGGH42THS"),
            ["Microsoft.MicrosoftOfficeHub"] = ("Microsoft 365 Hub", "Promotions", "9WZDNCRD29V9"),
            ["Microsoft.MicrosoftSolitaireCollection"] = ("Solitaire Collection", "Games", "9WZDNCRFHWD2"),
            ["Microsoft.MixedReality.Portal"] = ("Mixed Reality Portal", "Media", "9NG1H8B3ZC7M"),
            ["Microsoft.People"] = ("Microsoft People", "Communication", "9NBLGGH10PG8"),
            ["Microsoft.PowerAutomateDesktop"] = ("Power Automate", "Microsoft Utilities", "9NFTCH6J7FHV"),
            ["Microsoft.SkypeApp"] = ("Skype", "Communication", "9WZDNCRFJ364"),
            ["Microsoft.Todos"] = ("Microsoft To Do", "Productivity", "9NBLGGH5R558"),
            ["Microsoft.WindowsAlarms"] = ("Clock & Alarms", "Productivity", "9WZDNCRFJ3PR"),
            ["Microsoft.WindowsFeedbackHub"] = ("Feedback Hub", "Diagnostics", "9NBLGGH4R32N"),
            ["Microsoft.WindowsMaps"] = ("Windows Maps", "Maps", "9WZDNCRDTBVB"),
            ["Microsoft.WindowsSoundRecorder"] = ("Sound Recorder", "Media", "9WZDNCRFHWKN"),
            ["Microsoft.YourPhone"] = ("Phone Link", "Communication", "9NMPJ99VJBWV"),
            ["Microsoft.ZuneMusic"] = ("Media Player / Groove", "Media", "9WZDNCRFJ3PT"),
            ["Microsoft.ZuneVideo"] = ("Movies & TV", "Media", "9WZDNCRFJ3P2"),
            ["MicrosoftCorporationII.QuickAssist"] = ("Quick Assist", "Microsoft Utilities", "9P7BP5VNWKX5"),
            ["Clipchamp.Clipchamp"] = ("Microsoft Clipchamp", "Media", "9P1J8S7CCWWT"),
            ["Disney.37853FC22B2CE"] = ("Disney+", "Third-Party Promo", null),
            ["SpotifyAB.SpotifyMusic"] = ("Spotify", "Third-Party Promo", "9NCBCSZSJRSB"),
            ["BytedancePte.Ltd.TikTok"] = ("TikTok", "Third-Party Promo", null),
            ["Microsoft.549981C3F5F10"] = ("Cortana", "Legacy Assistant", null),
            ["Microsoft.GamingApp"] = ("Xbox App", "Gaming", "9MV0B5HZVK9Z"),
            ["Microsoft.XboxGamingOverlay"] = ("Xbox Game Bar", "Gaming", "9NZKPSTSNW4P"),
            ["Microsoft.XboxSpeechToTextOverlay"] = ("Xbox Speech Overlay", "Gaming", null),
            ["Microsoft.Xbox.TCUI"] = ("Xbox TCUI", "Gaming", null),
            ["Microsoft.Copilot"] = ("Microsoft Copilot", "AI & Promotions", "9NHT9RB2F4HD"),
            ["MSTeams"] = ("Microsoft Teams (New)", "Communication", "XP8BT8DW290MPQ"),
            ["MicrosoftTeams"] = ("Microsoft Teams (Legacy)", "Communication", null),
            ["Microsoft.OutlookForWindows"] = ("Outlook for Windows (New)", "Communication", "9NRX63209R7B"),
            ["Microsoft.Windows.DevHome"] = ("Dev Home", "Developer Promo", "9N8MHTPHNGVV"),
            ["MicrosoftCorporationII.MicrosoftFamily"] = ("Microsoft Family Safety", "Promotions", "9PDJDJS743XF"),
            ["microsoft.windowscommunicationsapps"] = ("Mail & Calendar", "Communication", null),
            ["Microsoft.MSPaint"] = ("Paint 3D", "Creative", null),
            ["Microsoft.Office.OneNote"] = ("OneNote for Windows 10", "Productivity", null),
            ["Microsoft.XboxApp"] = ("Xbox Console Companion", "Gaming", null),
            ["Microsoft.StartExperiencesApp"] = ("Start Experiences Feed", "Promotions", null),
            ["Microsoft.WidgetsPlatformRuntime"] = ("Widgets Platform Runtime", "News & Feeds", null),
            ["MicrosoftWindows.CrossDevice"] = ("Cross Device Experience", "Communication", null),
            ["Microsoft.Whiteboard"] = ("Microsoft Whiteboard", "Productivity", "9MSPC6MP8FM4"),
            ["Microsoft.MicrosoftPowerBIForWindows"] = ("Power BI", "Productivity", "9NBLGGH3L881"),
            ["OutlookPWA"] = ("Outlook Web App (PWA)", "Communication", null)
        };

    public AppxManagerService(IProcessRunner processRunner, LogService log, IRegistryAccessor? registry = null)
    {
        _processRunner = processRunner;
        _log = log;
        _registry = registry;
    }

    public static bool IsProtectedPackage(string packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            return true;
        }

        if (ProtectedExactNames.Any(p => p.Equals(packageName, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return ProtectedPrefixes.Any(prefix => packageName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    public static AppxPackageItem ClassifyPackage(
        string name,
        string packageFullName,
        string publisher,
        string version,
        bool isProvisioned,
        bool isFramework = false,
        bool nonRemovable = false,
        string packageFamilyName = "")
    {
        var isProtected = isFramework || nonRemovable || IsProtectedPackage(name);
        string protectionReason = string.Empty;
        if (isProtected)
        {
            protectionReason = isFramework
                ? "System runtime framework dependency"
                : nonRemovable
                    ? "Windows core non-removable package"
                    : "Protected critical system allowlist";
        }

        AppxSafetyClassification classification;
        string displayName = name;
        string category = "System & Other";
        string? wingetId = null;

        if (isProtected)
        {
            classification = AppxSafetyClassification.Protected;
            category = "Protected Core";
        }
        else if (KnownBloatware.TryGetValue(name, out var info))
        {
            classification = AppxSafetyClassification.SafeToRemove;
            displayName = info.DisplayName;
            category = info.Category;
            wingetId = info.WingetId;
        }
        else
        {
            classification = AppxSafetyClassification.Optional;
            if (name.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase))
            {
                displayName = name["Microsoft.".Length..];
                category = "Microsoft App";
            }
        }

        return new AppxPackageItem
        {
            Name = name,
            PackageFullName = packageFullName,
            PackageFamilyName = packageFamilyName,
            DisplayName = displayName,
            Publisher = publisher,
            Version = version,
            Category = category,
            IsProvisioned = isProvisioned,
            Classification = classification,
            ProtectionReason = protectionReason,
            WingetId = wingetId
        };
    }

    public async Task<IReadOnlyList<AppxPackageItem>> ScanInstalledPackagesAsync(CancellationToken ct = default)
    {
        const string script =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "$prov = @{}; " +
            "foreach ($p in (Get-AppxProvisionedPackage -Online)) { if ($p.DisplayName) { $prov[$p.DisplayName] = $true } }; " +
            "$raw = @(Get-AppxPackage -AllUsers); " +
            "if ($raw.Count -eq 0) { $raw = @(Get-AppxPackage) }; " +
            "$items = $raw | Where-Object { $_.SignatureKind -ne 'System' -or $_.IsFramework -eq $false } | ForEach-Object { " +
            "  [PSCustomObject]@{ " +
            "    Name = $_.Name; " +
            "    PackageFullName = $_.PackageFullName; " +
            "    PackageFamilyName = $_.PackageFamilyName; " +
            "    Publisher = $_.Publisher; " +
            "    Version = [string]$_.Version; " +
            "    IsFramework = [bool]$_.IsFramework; " +
            "    NonRemovable = [bool]$_.NonRemovable; " +
            "    IsProvisioned = [bool]$prov.ContainsKey($_.Name) " +
            "  } " +
            "}; " +
            "$items | ConvertTo-Json -Compress";

        var res = await _processRunner
            .RunAsync("powershell.exe", PowerShellHelper.BuildArguments(script), TimeSpan.FromSeconds(60), ct)
            .ConfigureAwait(false);

        if (!res.Succeeded || string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            var err = PowerShellHelper.ExtractError(res, "No UWP packages returned.");
            _log.Warning("Appx", $"Unable to enumerate UWP packages: {err}");
            return [];
        }

        var packages = new List<AppxPackageItem>();
        try
        {
            using var doc = JsonDocument.Parse(res.StandardOutput);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in root.EnumerateArray())
                {
                    AddParsedPackage(packages, el);
                }
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                AddParsedPackage(packages, root);
            }
        }
        catch (Exception ex)
        {
            _log.Error("Appx", $"Failed to parse Appx package inventory JSON: {ex.Message}");
        }

        // Urutkan: SafeToRemove terlebih dahulu, lalu Optional, lalu Protected
        return packages
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(p => p.Classification)
            .ThenBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<AppxOperationResult>> RemovePackagesAsync(
        IEnumerable<AppxPackageItem> packages,
        bool removeProvisioned = true,
        CancellationToken ct = default)
    {
        var results = new List<AppxOperationResult>();

        foreach (var pkg in packages)
        {
            ct.ThrowIfCancellationRequested();

            if (pkg.IsProtected || IsProtectedPackage(pkg.Name))
            {
                var msg = $"Blocked: '{pkg.Name}' is protected by system safety allowlist.";
                _log.Warning("Appx", msg);
                results.Add(new AppxOperationResult(pkg.Name, false, msg));
                continue;
            }

            var escapedName = PowerShellHelper.EscapeSingleQuoted(pkg.Name);
            var escapedFull = PowerShellHelper.EscapeSingleQuoted(pkg.PackageFullName);
            var escapedFamily = PowerShellHelper.EscapeSingleQuoted(pkg.PackageFamilyName);
            var script = new StringBuilder();
            script.Append("$ErrorActionPreference = 'Stop'; ");
            script.Append("$fams = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase); ");
            if (!string.IsNullOrWhiteSpace(escapedFamily))
            {
                script.Append($"[void]$fams.Add('{escapedFamily}'); ");
            }
            script.Append($"$pkgs = @(Get-AppxPackage -AllUsers -Name '{escapedName}' -ErrorAction SilentlyContinue); ");
            script.Append($"if ($pkgs.Count -eq 0) {{ $pkgs = @(Get-AppxPackage -Name '{escapedName}' -ErrorAction SilentlyContinue); }} ");
            script.Append("foreach ($p in $pkgs) { ");
            script.Append("if (-not [string]::IsNullOrWhiteSpace($p.PackageFamilyName)) { [void]$fams.Add($p.PackageFamilyName) }; ");
            script.Append("try { Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction Stop } ");
            script.Append("catch { Remove-AppxPackage -Package $p.PackageFullName -ErrorAction Stop } ");
            script.Append("}; ");
            script.Append("$fallbackErr = $null; ");
            if (!string.IsNullOrWhiteSpace(escapedFull))
            {
                if (removeProvisioned)
                {
                    script.Append($"if ($pkgs.Count -eq 0) {{ try {{ Remove-AppxPackage -Package '{escapedFull}' -AllUsers -ErrorAction Stop }} catch {{ try {{ Remove-AppxPackage -Package '{escapedFull}' -ErrorAction Stop }} catch {{ $fallbackErr = $_ }} }} }}; ");
                }
                else
                {
                    script.Append($"if ($pkgs.Count -eq 0) {{ try {{ Remove-AppxPackage -Package '{escapedFull}' -AllUsers -ErrorAction Stop }} catch {{ Remove-AppxPackage -Package '{escapedFull}' -ErrorAction Stop }} }}; ");
                }
            }
            if (removeProvisioned)
            {
                script.Append($"$provs = @(Get-AppxProvisionedPackage -Online | Where-Object {{ $_.DisplayName -eq '{escapedName}' }}); ");
                script.Append("foreach ($pr in $provs) { Remove-AppxProvisionedPackage -Online -PackageName $pr.PackageName -ErrorAction Stop | Out-Null }; ");
                script.Append("if ($pkgs.Count -eq 0 -and $provs.Count -eq 0 -and $null -ne $fallbackErr) { throw $fallbackErr }; ");
                script.Append("$deprovRoot = 'HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Appx\\AppxAllUserStore\\Deprovisioned'; ");
                script.Append("if (-not (Test-Path $deprovRoot)) { New-Item -Path $deprovRoot -Force | Out-Null }; ");
                script.Append("foreach ($fam in $fams) { if (-not [string]::IsNullOrWhiteSpace($fam)) { New-Item -Path (Join-Path $deprovRoot $fam) -Force | Out-Null } }; ");
            }

            var res = await _processRunner
                .RunAsync("powershell.exe", PowerShellHelper.BuildArguments(script.ToString()), TimeSpan.FromSeconds(60), ct)
                .ConfigureAwait(false);

            if (res.Succeeded)
            {
                _log.Success("Appx", $"Removed package: {pkg.DisplayName} ({pkg.Name})");
                results.Add(new AppxOperationResult(pkg.Name, true, "Removed successfully."));
            }
            else
            {
                var err = PowerShellHelper.ExtractError(res, $"Failed to remove '{pkg.Name}'.");
                _log.Error("Appx", $"Failed to remove '{pkg.Name}': {err}");
                results.Add(new AppxOperationResult(pkg.Name, false, err));
            }
        }

        return results;
    }

    public async Task<AppxOperationResult> ReinstallViaWingetAsync(AppxPackageItem package, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(package.WingetId))
        {
            return new AppxOperationResult(package.Name, false, "No Winget/Store ID mapped for this package.");
        }

        var wingetId = package.WingetId.Trim();
        if (wingetId.Any(ch => char.IsWhiteSpace(ch) || ch is '"' or '\'' or '\r' or '\n' or '\0'))
        {
            return new AppxOperationResult(package.Name, false, "Invalid Winget package identifier.");
        }

        // Hapus penanda Deprovisioned sebelum instalasi ulang agar Microsoft Store / Winget tidak terblokir
        if (_registry is not null && !string.IsNullOrWhiteSpace(package.PackageFamilyName))
        {
            var fam = package.PackageFamilyName.Trim();
            if (!fam.Contains('\\') && !fam.Contains('/') && !fam.Contains("..")
                && !fam.Any(ch => char.IsWhiteSpace(ch) || ch is '"' or '\'' or '\r' or '\n' or '\0'))
            {
                try
                {
                    _registry.DeleteSubKeyTree(
                        RegistryRootHive.LocalMachine,
                        $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Deprovisioned\{fam}");
                }
                catch
                {
                    // Abaikan bila subkey tidak ada atau gagal dibersihkan
                }
            }
        }

        var args = $"install --id {wingetId} --source msstore --accept-package-agreements --accept-source-agreements --silent";
        _log.Info("Appx", $"Reinstalling '{package.DisplayName}' via winget ({wingetId})...");

        var res = await _processRunner
            .RunAsync("winget.exe", args, TimeSpan.FromMinutes(3), ct)
            .ConfigureAwait(false);

        if (res.Succeeded)
        {
            _log.Success("Appx", $"Reinstalled '{package.DisplayName}' via winget.");
            return new AppxOperationResult(package.Name, true, "Reinstalled via winget.");
        }

        var rawErr = string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError;
        var err = PowerShellHelper.CleanConsoleOutput(rawErr);
        if (string.IsNullOrWhiteSpace(err))
        {
            err = $"winget exited with code {res.ExitCode}.";
        }
        _log.Error("Appx", $"Winget reinstall failed for '{package.DisplayName}': {err}");
        return new AppxOperationResult(package.Name, false, err);
    }

    private static void AddParsedPackage(List<AppxPackageItem> target, JsonElement el)
    {
        var name = el.TryGetProperty("Name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var fullName = el.TryGetProperty("PackageFullName", out var fn) ? fn.GetString() ?? string.Empty : string.Empty;
        var familyName = el.TryGetProperty("PackageFamilyName", out var fam) ? fam.GetString() ?? string.Empty : string.Empty;
        var publisher = el.TryGetProperty("Publisher", out var pub) ? pub.GetString() ?? string.Empty : string.Empty;
        var version = el.TryGetProperty("Version", out var ver) ? ver.GetString() ?? string.Empty : string.Empty;
        var isFramework = el.TryGetProperty("IsFramework", out var fw) && fw.ValueKind == JsonValueKind.True;
        var nonRemovable = el.TryGetProperty("NonRemovable", out var nr) && nr.ValueKind == JsonValueKind.True;
        var isProvisioned = el.TryGetProperty("IsProvisioned", out var prov) && prov.ValueKind == JsonValueKind.True;

        target.Add(ClassifyPackage(name, fullName, publisher, version, isProvisioned, isFramework, nonRemovable, familyName));
    }
}
