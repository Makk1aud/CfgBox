using System.IO;
using System.Security;
using System.Text.RegularExpressions;

namespace CfgBox;

internal static class DiscoveryPaths
{
    static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    internal static bool SafeRelative(string value) =>
        !string.IsNullOrEmpty(value) && value.Split('/').All(SafeName);

    internal static string Native(string path) => path.Replace('/', Path.DirectorySeparatorChar);

    internal static bool SafeName(string name)
    {
        if (name.Length is 0 or > 255 || name[^1] is ' ' or '.') return false;
        if (name.IndexOfAny(InvalidNameChars) >= 0 || name.Contains('~')) return false;
        return !IsReservedDeviceName(name);
    }

    internal static bool IsReservedDeviceName(string name) =>
        Regex.IsMatch(name, @"\A(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³]) *(\.|\z)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool Unavailable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException;

    // Reject junctions and links, including those above directories yet to be created.
    internal static bool PlainPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        var root = Path.GetPathRoot(path)!;
        var current = root;
        foreach (var part in path[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return true; }
            catch (Exception ex) when (Unavailable(ex)) { return false; }
        }
        return true;
    }

    internal static IEnumerable<string> Children(string folder, bool directories)
    {
        if (!PlainPath(folder)) return [];
        try
        {
            var entries = directories ? Directory.GetDirectories(folder) : Directory.GetFiles(folder);
            return entries.Select(path => Path.GetFileName(path));
        }
        catch (Exception ex) when (Unavailable(ex)) { return []; }
    }
}
