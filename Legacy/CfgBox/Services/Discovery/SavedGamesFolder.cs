using System.Runtime.InteropServices;

namespace CfgBox;

internal static class SavedGamesFolder
{
    // FOLDERID_SavedGames can be redirected independently of the user profile.
    static readonly Guid FolderId = new("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
    const uint DontVerify = 0x4000;

    internal static string? Current()
    {
        int result = SHGetKnownFolderPath(in FolderId, DontVerify, IntPtr.Zero, out var path);
        try { return result == 0 ? Marshal.PtrToStringUni(path) : null; }
        finally { Marshal.FreeCoTaskMem(path); }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHGetKnownFolderPath(in Guid id, uint flags, IntPtr token, out IntPtr path);
}
