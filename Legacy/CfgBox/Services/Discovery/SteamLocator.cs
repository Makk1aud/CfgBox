using System.IO;
using static CfgBox.DiscoveryPaths;

namespace CfgBox;

internal sealed class SteamLocator(ISteamEnvironment environment)
{
    static readonly SteamLocator Default = new(new SteamEnvironment());

    internal static string FindSteam() => Default.Installation();
    internal static string? FindSteamFile(string relative) => Default.LocateFile(relative);
    internal static IEnumerable<string> SteamLibraries(string steam) =>
        Default.Libraries(steam);

    internal static string? FindLibraryPath(IEnumerable<string> libraries, string relative, Func<string, bool> exists) =>
        Default.FirstMatch(libraries, relative, exists);

    bool IsInstallationDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return false;
        return environment.PlainPath(Path.GetFullPath(path)) && environment.DirectoryExists(path);
    }

    internal string Installation()
    {
        var settings = environment.Settings;
        foreach (var (key, name) in settings.Registry)
        {
            try
            {
                if (environment.RegistryValue(key, name) is string path && IsInstallationDirectory(path))
                    return path;
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
        return Path.Combine(environment.ProgramFiles, settings.Fallback);
    }

    internal string? LocateFile(string relative) =>
        SafeRelative(relative) ? FirstMatch(Libraries(Installation()), Native(relative), environment.FileExists) : null;

    string? FirstMatch(IEnumerable<string> libraries, string relative, Func<string, bool> exists)
    {
        foreach (var library in libraries)
        {
            var candidate = Path.GetFullPath(Path.Combine(library, relative));
            if (environment.PlainPath(candidate) && exists(candidate)) return candidate;
        }
        return null;
    }

    internal IEnumerable<string> Libraries(string steam)
    {
        yield return steam;
        foreach (var folder in AdditionalLibraries(steam)) yield return folder;
    }

    List<string> AdditionalLibraries(string steam)
    {
        var folders = new List<string>();
        var vdf = Path.Combine(steam, Native(environment.Settings.Libraries));
        if (!environment.PlainPath(vdf)) return folders;
        try
        {
            foreach (var line in environment.ReadLines(vdf))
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
