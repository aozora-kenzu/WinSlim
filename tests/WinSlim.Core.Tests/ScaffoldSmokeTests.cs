using WinSlim.Core;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian dasar untuk memastikan metadata dan scaffolding solution valid pada Tahap 1
public sealed class ScaffoldSmokeTests
{
    [Fact]
    public void AppMetadata_ShouldMatchProjectIdentity()
    {
        Assert.Equal("WinSlim", AppMetadata.AppName);
        Assert.Equal("1.0.3", AppMetadata.Version);
        Assert.Equal("Aozora Kenzu", AppMetadata.Developer);
        Assert.Equal("AKZ Team", AppMetadata.Organization);
        Assert.Equal("aozora@botsec.dev", AppMetadata.Email);
    }
}
