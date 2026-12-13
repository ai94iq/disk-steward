using System.Runtime.Versioning;
using DiskSteward.Core.Safety;

namespace DiskSteward.Core.Tests.Safety;

[SupportedOSPlatform("windows")]
public sealed class WindowsRecycleBinTests
{
    [Fact]
    public void A_device_path_is_refused_before_the_shell_call()
    {
        var bin = new WindowsRecycleBin();

        var error = Assert.Throws<IOException>(() => bin.MoveToRecycleBin([@"\\?\C:\Temp\x.tmp"]));

        Assert.Contains("device path", error.Message);
    }

    [Fact]
    public void A_path_over_the_shell_limit_is_refused_with_its_reason()
    {
        var bin = new WindowsRecycleBin();
        var longPath = @"C:\" + new string('a', 300) + ".tmp";

        var error = Assert.Throws<IOException>(() => bin.MoveToRecycleBin([longPath]));

        Assert.Contains("259", error.Message);
    }
}
