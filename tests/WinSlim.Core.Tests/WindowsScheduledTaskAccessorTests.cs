using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian parsing XML schtasks.exe yang independen terhadap bahasa OS serta validasi path
public sealed class WindowsScheduledTaskAccessorTests
{
    private sealed class XmlTaskFakeRunner : IProcessRunner
    {
        public int ExitCode { get; init; }
        public string Output { get; init; } = string.Empty;
        public string? LastArguments { get; private set; }

        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            LastArguments = arguments;
            return Task.FromResult(new ProcessExecutionResult(ExitCode, Output, string.Empty, false));
        }
    }

    [Fact]
    public async Task GetTaskStateAsync_ShouldParseDisabledXmlWithUtf16AndNamespace()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.6" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Settings>
                <Enabled>false</Enabled>
              </Settings>
            </Task>
            """;

        var runner = new XmlTaskFakeRunner { Output = xml };
        var accessor = new WindowsScheduledTaskAccessor(runner);

        var snap = await accessor.GetTaskStateAsync(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator");
        Assert.True(snap.Exists);
        Assert.False(snap.IsEnabled);
        Assert.Equal("Disabled", snap.StateText);
        Assert.Contains("/XML", runner.LastArguments);
    }

    [Fact]
    public async Task GetTaskStateAsync_ShouldIgnoreTriggerEnabledTagAndDefaultSettingsToTrue()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.6" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
              </Settings>
              <Triggers>
                <TimeTrigger>
                  <Enabled>false</Enabled>
                </TimeTrigger>
              </Triggers>
            </Task>
            """;

        var runner = new XmlTaskFakeRunner { Output = xml };
        var accessor = new WindowsScheduledTaskAccessor(runner);

        var snap = await accessor.GetTaskStateAsync(@"\Microsoft\Windows\SomeTask");
        Assert.True(snap.Exists);
        Assert.True(snap.IsEnabled);
        Assert.Equal("Ready", snap.StateText);
    }

    [Fact]
    public async Task GetTaskStateAsync_And_SetTaskEnabledAsync_ShouldRejectInvalidPathAndHandleMissingTask()
    {
        var runner = new XmlTaskFakeRunner { ExitCode = 1, Output = string.Empty };
        var accessor = new WindowsScheduledTaskAccessor(runner);

        var missing = await accessor.GetTaskStateAsync(@"\Microsoft\Windows\Missing");
        Assert.False(missing.Exists);

        var invalid = await accessor.GetTaskStateAsync("\\Bad\"Task");
        Assert.False(invalid.Exists);

        await Assert.ThrowsAsync<ArgumentException>(() => accessor.SetTaskEnabledAsync("\\Bad\"Task", false));
    }
}
