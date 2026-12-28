using System.IO;
using Microsoft.Win32;

namespace CfgBox;

public sealed partial class Catalog
{
    private static bool IsInstallationDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return false;
        return PlainPath(Path.GetFullPath(path)) && Directory.Exists(path);
    }

    private static string FindSteam()
    {
        var settings = SettingsLoader.Paths.Steam;
        foreach (var (key, name) in settings.Registry)
        {
            try
            {
                if (Registry.GetValue(key, name, null) is string path && IsInstallationDirectory(path))
                    return path;
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), settings.Fallback);
    }

    internal static string? FindSteamFile(string relative) =>
        SafeRelative(relative) ? FindLibraryPath(FindSteam(), Native(relative), File.Exists) : null;

    private static string? FindLibraryPath(string steam, string relative, Func<string, bool> exists)
    {
        foreach (var library in SteamLibraries(steam))
        {
            var candidate = Path.GetFullPath(Path.Combine(library, relative));
            if (PlainPath(candidate) && exists(candidate)) return candidate;
        }
        return null;
    }

    private static IEnumerable<string> SteamLibraries(string steam)
    {
        yield return steam;
        foreach (var folder in AdditionalLibraries(steam)) yield return folder;
    }

    private static List<string> AdditionalLibraries(string steam)
    {
        var folders = new List<string>();
        var vdf = Path.Combine(steam, Native(SettingsLoader.Paths.Steam.Libraries));
        if (!PlainPath(vdf)) return folders;
        try
        {
            foreach (var line in File.ReadLines(vdf))
            {
                var fields = line.Split('"');
                if (fields.Length < 5 || fields[1] != "path") continue;
                var library = fields[3].Replace(@"\\", @"\");
                if (IsInstallationDirectory(library)) folders.Add(Path.GetFullPath(library));
            }
        }
        catch (Exception ex) when (Unavailable(ex)) { }
        return folders;
    }
}
