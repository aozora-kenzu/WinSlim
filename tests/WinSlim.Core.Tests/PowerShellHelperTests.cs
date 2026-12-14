using System.Text;
using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian pembersihan CLIXML PowerShell, ANSI output, normalisasi LogService, dan WindowsRestorePointService
public sealed class PowerShellHelperTests
{
    private const string SampleCliXmlWithProgressAndError =
        "#< CLIXML\r\n" +
        "<Objs Version=\"1.1.0.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\">" +
        "<Obj S=\"progress\" RefId=\"0\"><TN RefId=\"0\"><T>System.Management.Automation.PSCustomObject</T></TN>" +
        "<MS><S N=\"Activity\">Preparing modules for first use.</S></MS></Obj>" +
        "<S S=\"Error\">Set-MpPreference : Invalid class _x000D__x000A_</S>" +
        "<S S=\"Error\">At line:1 char:182_x000D__x000A_</S>" +
        "<S S=\"Error\">+ ... rActionPreference = 'Stop'; Set-MpPreference -ScanAvgCPULoadFactor 15_x000D__x000A_</S>" +
        "<S S=\"Error\">+                                 ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~_x000D__x000A_</S>" +
        "<S S=\"Error\">    + CategoryInfo          : MetadataError (MSFT_MpPreference) [Set-MpPreference], CimException_x000D__x000A_</S>" +
        "<S S=\"Error\">    + FullyQualifiedErrorId : HRESULT 0x80041010,Set-MpPreference_x000D__x000A_</S>" +
        "</Objs>";

    [Fact]
    public void EncodeCommand_ShouldPrependSilentlyContinueProgressPreference()
    {
        var args = PowerShellHelper.BuildArguments("Get-Date");
        var idx = args.IndexOf("-EncodedCommand ", StringComparison.OrdinalIgnoreCase);
        Assert.True(idx >= 0);

        var b64 = args[(idx + "-EncodedCommand ".Length)..].Trim();
        var decoded = Encoding.Unicode.GetString(Convert.FromBase64String(b64));

        Assert.Contains("$ProgressPreference = 'SilentlyContinue';", decoded, StringComparison.Ordinal);
        Assert.EndsWith("Get-Date", decoded, StringComparison.Ordinal);
    }

    [Fact]
    public void CleanCliXml_ShouldExtractCleanErrorAndDropProgressAndCaretNoise()
    {
        var cleaned = PowerShellHelper.CleanCliXml(SampleCliXmlWithProgressAndError);

        Assert.Equal("Set-MpPreference : Invalid class", cleaned);
        Assert.DoesNotContain("CLIXML", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<Obj", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("At line:", cleaned, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CategoryInfo", cleaned, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CleanCliXml_ProgressOnlyShouldReturnEmptyAndExtractErrorShouldUseFallback()
    {
        const string progressOnly =
            "#< CLIXML\r\n" +
            "<Objs Version=\"1.1.0.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\">" +
            "<Obj S=\"progress\" RefId=\"0\"><MS><S N=\"Activity\">Preparing modules</S></MS></Obj></Objs>";

        Assert.Equal(string.Empty, PowerShellHelper.CleanCliXml(progressOnly));

        var res = new ProcessExecutionResult(1, string.Empty, progressOnly, false);
        Assert.Equal("Custom fallback message", PowerShellHelper.ExtractError(res, "Custom fallback message"));
    }

    [Fact]
    public void CleanCliXml_MalformedTruncatedXmlShouldNotThrow()
    {
        const string malformed =
            "#< CLIXML\r\n<Objs Version=\"1.1.0.1\"><Obj S=\"progress\"><MS><S N=\"Activity\">Load</S></MS></Obj>" +
            "<S S=\"Error\">Access is denied_x000D__x000A_</S><S S=\"Error\">truncated";

        var cleaned = PowerShellHelper.CleanCliXml(malformed);

        Assert.Equal("Access is denied", cleaned);
        Assert.DoesNotContain("<S", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public void CleanConsoleOutput_ShouldStripAnsiAndWingetSpinnerFrames()
    {
        const string raw =
            "\x1B[?25l   -\r   \\\r   |\r   /\rFailed to find package in msstore\r\n" +
            "No package found matching input criteria.\x1B[0m";

        var cleaned = PowerShellHelper.CleanConsoleOutput(raw);

        Assert.Equal("Failed to find package in msstore | No package found matching input criteria.", cleaned);
    }

    [Fact]
    public void LogService_ShouldFlattenMultilineMessagesToSingleLine()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));

        log.Error("Test", "First line\r\nSecond line\n\tThird   line");
        var snap = log.GetSnapshot();

        Assert.Single(snap);
        Assert.Equal("First line Second line Third line", snap[0].Message);
        Assert.DoesNotContain("\n", snap[0].FormattedLine, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", snap[0].FormattedLine, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WindowsRestorePointService_ShouldExtractCleanCliXmlErrors()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));

        const string freqCliXml =
            "#< CLIXML\r\n<Objs Version=\"1.1.0.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\">" +
            "<S S=\"Error\">Checkpoint-Computer : A new system restore point cannot be created because one has already been created within the past 1440 minutes. The frequency of restore point creation can be changed..._x000D__x000A_</S></Objs>";

        var freqSvc = new WindowsRestorePointService(new FixedErrorRunner(freqCliXml), log);
        var freqRes = await freqSvc.CreateRestorePointAsync("Pre-check");
        Assert.False(freqRes.Succeeded);
        Assert.Contains("24 hours", freqRes.Message, StringComparison.OrdinalIgnoreCase);

        const string disabledCliXml =
            "#< CLIXML\r\n<Objs Version=\"1.1.0.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\">" +
            "<S S=\"Error\">Checkpoint-Computer : System restore is disabled on this drive._x000D__x000A_</S>" +
            "<S S=\"Error\">At line:1 char:1_x000D__x000A_</S></Objs>";

        var disSvc = new WindowsRestorePointService(new FixedErrorRunner(disabledCliXml), log);
        var disRes = await disSvc.CreateRestorePointAsync("Pre-check");
        Assert.False(disRes.Succeeded);
        Assert.Equal("Checkpoint-Computer : System restore is disabled on this drive.", disRes.Message);
        Assert.DoesNotContain("CLIXML", disRes.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FixedErrorRunner(string stderr) : IProcessRunner
    {
        public Task<ProcessExecutionResult> RunAsync(string fileName, string arguments, TimeSpan? timeout = null, CancellationToken ct = default)
            => Task.FromResult(new ProcessExecutionResult(1, string.Empty, stderr, false));
    }
}
