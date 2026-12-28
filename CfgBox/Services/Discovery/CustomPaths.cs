using System.IO;
using static CfgBox.DiscoveryPaths;

namespace CfgBox;

internal sealed partial class CustomPaths
{
    readonly Dictionary<string, string> roots;
    readonly CustomFileIndex index;
    readonly bool searchDrives;
    readonly string[] libraries;
    readonly KeyValuePair<string, string>[] orderedRoots;
    readonly Dictionary<string, string> chosen = [];

    public CustomPaths(Dictionary<string, string> folders, string? profile, string? desktop, CustomFileIndex index, string[] libraries)
    {
        roots = new(folders);
        if (profile != null) roots["Profile"] = profile;
        if (desktop != null) roots["Desktop"] = desktop;
        orderedRoots = roots.OrderByDescending(pair => pair.Value.Length).ToArray();
        this.libraries = libraries;
        searchDrives = profile != null;
        this.index = index;
    }

    public string KeyFor(string path)
    {
        var key = PortableKey(Path.GetFullPath(path));
        if (!ValidKey(key)) throw new InvalidDataException($"Неподдерживаемый путь — {path}");
        return key;
    }

    string PortableKey(string path)
    {
        foreach (var library in libraries)
            if (RelativeTo(library, path) is { } file && file.Contains('/'))
                return "Library/" + file;

        foreach (var (name, root) in orderedRoots)
            if (RelativeTo(root, path) is { } relative) return name + "/" + relative;

        return "Disk/" + path[0] + "/" + path[3..].Replace('\\', '/');
    }

    static string? RelativeTo(string root, string path)
    {
        if (!Path.IsPathFullyQualified(root)) return null;
        var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
        return SafeRelative(relative) ? relative : null;
    }

    static bool ValidKey(string key) =>
        key.Length <= 1024 && key.Contains('/') && SafeRelative(key);

    internal bool Allowed(string path)
    {
        if (!PlainPath(path) || Directory.Exists(path)) return false;
        return !string.Equals(path, index.FilePath, StringComparison.OrdinalIgnoreCase);
    }

    public Config? Preview(string app, string key)
    {
        if (!ValidKey(key) || !CustomKey.Matches(app, key)) return null;
        var path = Destination(key);
        if (path == null || !Allowed(path)) path = "";
        return new Config(app, key, CustomKey.Label(key), path, 0);
    }

    string? Destination(string key)
    {
        var group = CustomKey.Folder(key);
        if (group != null && chosen.TryGetValue(group, out var folder))
            return Path.Combine(folder, Native(CustomKey.Relative(key)));
        if (chosen.TryGetValue(key, out var target)) return target;
        return Suggest(key);
    }

    string? Suggest(string key)
    {
        if (index.Saved.TryGetValue(key, out var saved) && Allowed(saved)) return saved;
        var parts = CustomKey.Portable(key).Split('/', 2);
        if (parts.Length < 2) return null;
        var relative = Native(parts[1]);
        if (parts[0] == "Disk") return FindOnDisk(relative);
        if (parts[0] == "Library")
            return SteamLocator.FindLibraryPath(libraries, relative, File.Exists)
                ?? SteamLocator.FindLibraryPath(libraries, relative, path => Directory.Exists(Path.GetDirectoryName(path)));
        if (!roots.TryGetValue(parts[0], out var root)) return null;
        return Path.IsPathFullyQualified(root) ? Path.Combine(root, relative) : null;
    }

    string? FindOnDisk(string relative)
    {
        if (!searchDrives || relative.Length < 3) return null;
        if (!char.IsAsciiLetter(relative[0]) || relative[1] != Path.DirectorySeparatorChar) return null;
        var matches = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed)
            .Select(d => Path.Combine(d.Name, relative[2..]))
            .Where(path => Allowed(path) && File.Exists(path)).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }
}
