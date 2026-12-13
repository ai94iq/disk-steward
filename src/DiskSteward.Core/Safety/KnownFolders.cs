using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DiskSteward.Core.Safety;

// The folder the user actually has, not the default one: a Downloads moved to another drive is
// a different path, and the protection list has to name it.
public static class KnownFolders
{
    private static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");
    private static readonly Guid Desktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");

    public static string DownloadsPath() => Path(Downloads);

    public static string DesktopPath() => Path(Desktop);

    private static string Path(Guid id)
    {
        if (!OperatingSystem.IsWindows()) return "";
        var folder = id;
        if (SHGetKnownFolderPath(ref folder, 0, IntPtr.Zero, out var pointer) != 0 || pointer == IntPtr.Zero) return "";
        try
        {
            return Marshal.PtrToStringUni(pointer) ?? "";
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
