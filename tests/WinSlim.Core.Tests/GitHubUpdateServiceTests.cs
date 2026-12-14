using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian perbandingan versi semantik dan pra-rilis di GitHubUpdateService
public sealed class GitHubUpdateServiceTests
{
    [Theory]
    [InlineData("1.0.0", "1.0.1", true)]
    [InlineData("1.0.0", "v1.1.0", true)]
    [InlineData("v1.0.0", "1.0.0", false)]
    [InlineData("1.2.0", "1.1.9", false)]
    [InlineData("1.0.0-beta", "1.0.0", true)]
    [InlineData("1.0.0", "1.0.0-beta", false)]
    public void IsNewerVersion_ShouldCompareSemanticAndPrereleaseVersionsAccurately(
        string current,
        string candidate,
        bool expected)
    {
        Assert.Equal(expected, GitHubUpdateService.IsNewerVersion(current, candidate));
    }
}
