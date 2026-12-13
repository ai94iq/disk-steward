using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DiskSteward.Core.Safety;

// Whether a volume can actually hold a recycled item. Drive type alone does not say: a fixed
// drive with the bin switched off per drive, or with the NoRecycleFiles policy set, deletes for
// good even though FOF_ALLOWUNDO is passed, so the guard asks the policy and the shell first.
public sealed class RecycleBinAvailability
{
    private const string PoliciesExplorer = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
    private const string BitBucketVolumes = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";

    private readonly ConcurrentDictionary<string, bool> _known = new(StringComparer.OrdinalIgnoreCase);

    public bool IsAvailable(string path) => Root(path) is { } root && _known.GetOrAdd(root, Probe);

    private static string? Root(string path)
    {
        try
        {
            return Path.GetPathRoot(Path.GetFullPath(path)) is { Length: >= 3 } root ? root : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static bool Probe(string root)
    {
        if (!OperatingSystem.IsWindows()) return false;
        if (PolicyDeletesPermanently() || VolumeDeletesPermanently(root)) return false;
        var info = new QueryInfo { Size = Marshal.SizeOf<QueryInfo>() };
        return SHQueryRecycleBinW(root, ref info) == 0;
    }

    private static bool PolicyDeletesPermanently() =>
        OperatingSystem.IsWindows()
        && (ReadFlag(Registry.LocalMachine, PoliciesExplorer, "NoRecycleFiles")
            || ReadFlag(Registry.CurrentUser, PoliciesExplorer, "NoRecycleFiles"));

    private static bool VolumeDeletesPermanently(string root)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var name = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(root, name, (uint)name.Capacity)) return false;
        var volume = name.ToString().TrimEnd('\\');
        return volume.Length > 0 && ReadFlag(Registry.CurrentUser, $@"{BitBucketVolumes}\{volume}", "NukeOnDelete");
    }

    private static bool ReadFlag(RegistryKey hive, string path, string name)
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var key = hive.OpenSubKey(path);
        return key?.GetValue(name) is int value && value == 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryInfo
    {
        public int Size;
        public long Bytes;
        public long Items;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBinW(string root, ref QueryInfo info);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder name, uint size);
}
