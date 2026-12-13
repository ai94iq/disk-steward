using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DiskSteward.Core.Safety;

// Why a volume would destroy an item instead of recycling it, independent of the shell call.
public interface IRecyclePolicy
{
    bool DeletesPermanently(string volumeRoot);
}

// The registry reads behind the policy, so the key names and DWORD values can be tested without
// writing to the machine.
public interface IRegistryFlags
{
    bool HasDword(RegistryHive hive, string path, string name);
}

// The documented settings that switch a bin off: NoRecycleFiles (machine or user policy) and
// NukeOnDelete on one volume's BitBucket entry.
[SupportedOSPlatform("windows")]
public sealed class WindowsRecyclePolicy(IRegistryFlags? flags = null) : IRecyclePolicy
{
    private const string PoliciesExplorer = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string BitBucketVolumes = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";

    private readonly IRegistryFlags _flags = flags ?? new RegistryFlags();

    public bool DeletesPermanently(string volumeRoot) =>
        PolicyDeletesPermanently() || VolumeDeletesPermanently(volumeRoot);

    private bool PolicyDeletesPermanently() =>
        _flags.HasDword(RegistryHive.LocalMachine, PoliciesExplorer, "NoRecycleFiles")
        || _flags.HasDword(RegistryHive.CurrentUser, PoliciesExplorer, "NoRecycleFiles");

    // Explorer names the key after the brace GUID alone ("...\Volume\{guid}"), while
    // GetVolumeNameForVolumeMountPoint returns "\\?\Volume{guid}\"; the prefix and slash are
    // dropped, or the lookup lands on a key Explorer never writes.
    private bool VolumeDeletesPermanently(string volumeRoot)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var name = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(volumeRoot, name, (uint)name.Capacity)) return false;
        var text = name.ToString();
        var open = text.IndexOf('{', StringComparison.Ordinal);
        var close = text.IndexOf('}', StringComparison.Ordinal);
        if (open < 0 || close <= open) return false;
        var volume = text[open..(close + 1)];
        return _flags.HasDword(RegistryHive.CurrentUser, $@"{BitBucketVolumes}\{volume}", "NukeOnDelete");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder name, uint size);

    [SupportedOSPlatform("windows")]
    private sealed class RegistryFlags : IRegistryFlags
    {
        public bool HasDword(RegistryHive hive, string path, string name)
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using var key = root.OpenSubKey(path);
            return key?.GetValue(name) is int value && value == 1;
        }
    }
}
