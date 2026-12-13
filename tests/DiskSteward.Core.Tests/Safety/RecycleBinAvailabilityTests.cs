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

    [Fact]
    public void A_policy_that_destroys_refuses_the_volume()
    {
        var availability = new RecycleBinAvailability(new DestroysPolicy());

        Assert.False(availability.IsAvailable(Path.GetTempPath()));
    }

    [Fact]
    public void The_policy_is_asked_once_per_volume_root()
    {
        var policy = new CountingPolicy();
        var availability = new RecycleBinAvailability(policy);

        availability.IsAvailable(Path.Combine(Path.GetTempPath(), "a.tmp"));
        availability.IsAvailable(Path.Combine(Path.GetTempPath(), "b.tmp"));

        Assert.Equal(1, policy.Calls);
        Assert.EndsWith(@"\", policy.Root, StringComparison.Ordinal);
    }

    private sealed class DestroysPolicy : IRecyclePolicy
    {
        public bool DeletesPermanently(string volumeRoot) => true;
    }

    private sealed class CountingPolicy : IRecyclePolicy
    {
        public int Calls { get; private set; }
        public string? Root { get; private set; }

        public bool DeletesPermanently(string volumeRoot)
        {
            Calls++;
            Root = volumeRoot;
            return false;
        }
    }
}
