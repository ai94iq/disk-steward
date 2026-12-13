using System.Runtime.Versioning;
using DiskSteward.Core.Safety;
using Microsoft.Win32;

namespace DiskSteward.Core.Tests.Safety;

[SupportedOSPlatform("windows")]
public sealed class RecyclePolicyTests
{
    private const string Policies = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string Volume = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";

    private static string Root() => Path.GetPathRoot(Path.GetTempPath())!;

    [Fact]
    public void The_user_policy_switches_recycling_off()
    {
        var policy = new WindowsRecyclePolicy(new Flags((RegistryHive.CurrentUser, Policies, "NoRecycleFiles")));

        Assert.True(policy.DeletesPermanently(Root()));
    }

    [Fact]
    public void The_machine_policy_switches_recycling_off()
    {
        var policy = new WindowsRecyclePolicy(new Flags((RegistryHive.LocalMachine, Policies, "NoRecycleFiles")));

        Assert.True(policy.DeletesPermanently(Root()));
    }

    [Fact]
    public void One_volume_nuke_on_delete_is_read_from_the_bitbucket_entry()
    {
        var policy = new WindowsRecyclePolicy(new Flags((RegistryHive.CurrentUser, Volume, "NukeOnDelete")));

        Assert.True(policy.DeletesPermanently(Root()));
    }

    [Fact]
    public void Nothing_set_leaves_recycling_on()
    {
        Assert.False(new WindowsRecyclePolicy(new Flags()).DeletesPermanently(Root()));
    }

    [Fact]
    public void The_volume_key_is_named_after_the_brace_guid()
    {
        var flags = new Flags();

        _ = new WindowsRecyclePolicy(flags).DeletesPermanently(Root());

        Assert.Matches(@"BitBucket\\Volume\\\{[0-9a-fA-F-]{36}\}$", flags.LastPath);
    }

    private sealed class Flags(params (RegistryHive Hive, string Path, string Name)[] set) : IRegistryFlags
    {
        public string? LastPath { get; private set; }

        public bool HasDword(RegistryHive hive, string path, string name)
        {
            LastPath = path;
            return set.Any(flag => flag.Hive == hive && flag.Name == name && (flag.Path == path || path.StartsWith(flag.Path + @"\", StringComparison.Ordinal)));
        }
    }
}
