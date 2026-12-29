using System.IO;
using static CfgBox.DiscoveryPaths;

namespace CfgBox;

internal sealed class BuiltInDiscovery
{
    readonly Dictionary<string, List<Mapping>> mappings = [];

    sealed record Mapping(string Root, ConfigRule Rule, FilePattern Pattern, bool HasDirectory, bool Companion = false);

    readonly string[] libraries;
    readonly IDiscoveryFiles disk;

    internal BuiltInDiscovery(IEnumerable<AppDefinition> apps, Dictionary<string, string> roots, string[] libraries,
        IDiscoveryFiles? disk = null)
    {
        this.disk = disk ?? new DiscoveryFiles();
        this.libraries = libraries;
        foreach (var app in apps)
            mappings[app.Name] = BuildMappings(app, roots);
    }

    private List<Mapping> BuildMappings(AppDefinition app, Dictionary<string, string> roots)
    {
        var rules = new List<Mapping>();
        foreach (var location in app.Locations)
        {
            var root = ResolveRoot(location, roots);
            if (root == null) continue;
            foreach (var rule in location.Files)
            {
                rules.Add(new(root, rule, new FilePattern(rule.Key), location.Directory.Length > 0));
                if (rule.Companion != null)
                    rules.Add(new(root, rule, new FilePattern(rule.Key + rule.Companion), location.Directory.Length > 0, Companion: true));
            }
        }
        return rules;
    }

    private string? ResolveRoot(ConfigLocation location, Dictionary<string, string> roots)
    {
        var relative = Native(location.Directory);
        if (location.Root == "SteamLibrary")
            return disk.LibraryDirectory(libraries, relative);

        var root = roots[location.Root];
        return Path.IsPathFullyQualified(root) ? Path.Combine(root, relative) : null;
    }

    public List<Config> Scan()
    {
        var files = new List<Config>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (app, rules) in mappings)
        foreach (var mapping in rules.Where(r => !r.Companion))
        foreach (var key in Enumerate(mapping.Pattern, mapping.Root, 0))
        {
            var file = Resolve(app, key);
            if (file == null || !seen.Add(file.Path)) continue;
            try
            {
                if (disk.Length(file.Path) is long size) files.Add(file with { Size = size });
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
        return files;
    }

    IEnumerable<string> Enumerate(FilePattern pattern, string folder, int index)
    {
        var part = pattern.Parts[index];
        if (part == FilePattern.ModToken)
        {
            foreach (var file in EnumerateMods(folder)) yield return file;
            yield break;
        }
        bool leaf = index == pattern.Parts.Length - 1;
        IEnumerable<string> names = part.Contains('{') ? disk.Children(folder, !leaf) : [part];
        foreach (var name in names)
        {
            if (!SafeName(name) || !pattern.Matches(index, name)) continue;
            if (leaf) yield return name;
            else
                foreach (var rest in Enumerate(pattern, Path.Combine(folder, name), index + 1))
                    yield return name + "/" + rest;
        }
    }

    IEnumerable<string> EnumerateMods(string folder, string prefix = "")
    {
        foreach (var name in disk.Children(folder, directories: false))
            if (FilePattern.IsMod(name)) yield return prefix + name;

        foreach (var child in disk.Children(folder, directories: true))
        {
            if (!SafeName(child) || prefix.Length + child.Length >= 512) continue;
            foreach (var file in EnumerateMods(Path.Combine(folder, child), prefix + child + "/"))
                yield return file;
        }
    }

    // Only the local definition selects a root. Archive keys have to match every segment.
    public Config? Resolve(string app, string key) =>
        Resolve(app, key, out _);

    Config? Resolve(string app, string key, out Mapping? matched)
    {
        matched = null;
        if (string.IsNullOrEmpty(app) || !mappings.TryGetValue(app, out var rules)) return null;
        if (key is not { Length: > 0 and <= 512 }) return null;
        var parts = key.Split('/');
        if (!parts.All(SafeName)) return null;
        var mapping = rules.FirstOrDefault(rule => MatchesKey(rule.Pattern, parts));
        if (mapping == null) return null;

        var path = ResolveFilePath(mapping, parts);
        if (path == null) return null;
        matched = mapping;
        return new Config(app, key, FormatLabel(mapping, parts), path, 0)
        {
            ConfigRoot = mapping.HasDirectory ? mapping.Root : Path.GetDirectoryName(path)
        };
    }

    private static bool MatchesKey(FilePattern pattern, string[] parts)
    {
        if (!pattern.AcceptsLength(parts.Length)) return false;
        if (pattern.IsModTree && !FilePattern.IsMod(parts[^1])) return false;
        for (int i = 0; i < pattern.FixedCount; i++)
            if (!pattern.Matches(i, parts[i])) return false;
        return true;
    }

    private string? ResolveFilePath(Mapping mapping, string[] parts)
    {
        var path = mapping.Root;
        for (int i = 0; i < parts.Length; i++)
        {
            path = Path.Combine(path, parts[i]);
            if (i >= mapping.Pattern.FixedCount || mapping.Pattern.Parts[i] != "{account}") continue;
            // Never create a Steam account directory from an archive.
            if (!disk.PlainPath(path) || !disk.DirectoryExists(path)) return null;
        }
        return disk.PlainPath(path) && !disk.DirectoryExists(path) ? path : null;
    }

    private static string FormatLabel(Mapping mapping, string[] parts)
    {
        if (mapping.Pattern.IsModTree)
            return $"{mapping.Rule.Label} · {string.Join("/", parts.Skip(mapping.Pattern.FixedCount))}";

        var label = mapping.Companion ? mapping.Rule.CompanionLabel! : mapping.Rule.Label;
        for (int i = 0; i < parts.Length; i++)
        {
            var token = mapping.Pattern.Parts[i];
            if (token.EndsWith(FilePattern.VersionToken, StringComparison.Ordinal))
                label = label.Replace(FilePattern.VersionToken, parts[i][(token.Length - FilePattern.VersionToken.Length)..]);
            if (token is "{account}" or "{profile}") label = label.Replace(token, parts[i]);
        }
        return $"{label} · {parts[^1]}";
    }

    private static bool IsCompanionOf(Mapping? companion, Mapping original) =>
        companion is { Companion: true } && companion.Rule == original.Rule;

    internal List<Config> DeletionFiles(IReadOnlyList<Config> files)
    {
        var result = files.ToList();
        foreach (var file in files)
        {
            Resolve(file.App, file.Key, out var match);
            if (match is not { Companion: false, Rule.Companion: { } suffix }) continue;
            var backup = Resolve(file.App, file.Key + suffix, out var companion);
            if (backup == null || !IsCompanionOf(companion, match))
                throw new IOException($"Не удалось проверить резервный файл для {file.Label}.");
            if (disk.Length(backup.Path) is long size) result.Add(backup with { Size = size });
        }
        return result;
    }
}
