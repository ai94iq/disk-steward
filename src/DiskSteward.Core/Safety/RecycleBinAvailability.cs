using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace DiskSteward.Core.Safety;

// Whether a volume can actually hold a recycled item. Drive type alone does not say: a fixed
// drive with the bin switched off per drive, or with the NoRecycleFiles policy set, deletes for
// good even though FOF_ALLOWUNDO is passed, so the guard asks the policy and the shell first.
public sealed class RecycleBinAvailability(IRecyclePolicy? policy = null)
{
    private readonly ConcurrentDictionary<string, bool> _known = new(StringComparer.OrdinalIgnoreCase);
    private IRecyclePolicy? _policy = policy;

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

    private bool Probe(string root)
    {
        if (!OperatingSystem.IsWindows()) return false;
        if ((_policy ??= new WindowsRecyclePolicy()).DeletesPermanently(root)) return false;
        var info = new QueryInfo { Size = Marshal.SizeOf<QueryInfo>() };
        return SHQueryRecycleBinW(root, ref info) == 0;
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
}
