using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DiskSteward.Core.Safety;

// SHFileOperation with FOF_ALLOWUNDO recycles instead of deleting. FOF_WANTNUKEWARNING makes
// Windows ask before it would delete permanently (an item too large for the bin), so a silent
// permanent delete cannot happen. Paths the shell cannot recycle (device paths, MAX_PATH
// overflow) are refused before the call, and calls are serialized: the doc does not promise the
// function is safe to enter twice at once, and Clean and Analyze can both recycle.
[SupportedOSPlatform("windows")]
public sealed class WindowsRecycleBin : IRecycleBin
{
    private const int MaxPath = 259;
    private static readonly object Gate = new();

    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;
    private const ushort FofWantNukeWarning = 0x4000;

    public void MoveToRecycleBin(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0) return;
        foreach (var path in paths) EnsureRecyclable(path);
        var operation = new ShFileOpStruct
        {
            Func = FoDelete,
            From = string.Join('\0', paths) + "\0\0", // the API takes a double-null-terminated list
            Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi | FofWantNukeWarning,
        };
        lock (Gate)
        {
            var code = SHFileOperationW(ref operation);
            if (operation.AnyOperationsAborted) throw new IOException("Recycling was cancelled.");
            if (code != 0) throw new IOException($"Windows did not recycle the item (code 0x{code:X}).");
        }
    }

    // SHFileOperation is documented to fail on \\?\ paths, and its MAX_PATH limit predates long
    // path support; saying why beats the shell's opaque error code.
    private static void EnsureRecyclable(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
            throw new IOException($"Windows cannot recycle a device path: {path}");
        if (path.Length > MaxPath)
            throw new IOException($"Windows cannot recycle a path over {MaxPath} characters: {path}");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref ShFileOpStruct operation);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr Window;
        public uint Func;
        [MarshalAs(UnmanagedType.LPWStr)] public string From;
        [MarshalAs(UnmanagedType.LPWStr)] public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool AnyOperationsAborted;
        public IntPtr NameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? ProgressTitle;
    }
}
