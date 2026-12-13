using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DiskSteward.Core.Safety;

// Why a volume would destroy an item instead of recycling it, independent of the shell call.
public interface IRecyclePolicy
{
    bool DeletesPermanently(string volumeRoot);
}

// The documented settings that switch a bin off: NoRecycleFiles (machine or user policy) and
// NukeOnDelete on one volume's BitBucket entry.
[SupportedOSPlatform("windows")]
public sealed class WindowsRecyclePolicy : IRecyclePolicy
{
    private const string PoliciesExplorer = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string BitBucketVolumes = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";

    public bool DeletesPermanently(string volumeRoot) =>
        PolicyDeletesPermanently() || VolumeDeletesPermanently(volumeRoot);

    private static bool PolicyDeletesPermanently() =>
        ReadFlag(Registry.LocalMachine, PoliciesExplorer, "NoRecycleFiles")
        || ReadFlag(Registry.CurrentUser, PoliciesExplorer, "NoRecycleFiles");

    private static bool VolumeDeletesPermanently(string volumeRoot)
    {
        var name = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(volumeRoot, name, (uint)name.Capacity)) return false;
        var volume = name.ToString().TrimEnd('\\');
        return volume.Length > 0 && ReadFlag(Registry.CurrentUser, $@"{BitBucketVolumes}\{volume}", "NukeOnDelete");
    }

    private static bool ReadFlag(RegistryKey hive, string path, string name)
    {
        using var key = hive.OpenSubKey(path);
        return key?.GetValue(name) is int value && value == 1;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder name, uint size);
}
