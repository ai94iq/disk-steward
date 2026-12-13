using DiskSteward.Core.Safety;

namespace DiskSteward.Core.Tests.Safety;

public sealed class RecycleBinAvailabilityTests
{
    [Fact]
    public void The_drive_holding_the_temp_folder_has_a_bin()
    {
        Assert.True(new RecycleBinAvailability().IsAvailable(Path.GetTempPath()));
    }

    [Fact]
    public void An_empty_path_is_not_available()
    {
        Assert.False(new RecycleBinAvailability().IsAvailable(""));
    }
}
