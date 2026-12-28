using System.IO;

namespace CfgBox;

public sealed partial class Catalog
{
    readonly Dictionary<string, AppDefinition> apps;
    internal IEnumerable<string> SupportedApps => apps.Keys;
    readonly Func<string, bool>? isRunning;
    readonly Dictionary<string, List<Mapping>> mappings = [];

    sealed record Mapping(string Root, ConfigRule Rule, FilePattern Pattern, bool Companion = false);

    public Catalog() : this(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolderOption.DoNotVerify), FindSteam(),
        local: UserFolder(Environment.SpecialFolder.LocalApplicationData),
        documents: UserFolder(Environment.SpecialFolder.MyDocuments),
        profile: UserFolder(Environment.SpecialFolder.UserProfile),
        desktop: UserFolder(Environment.SpecialFolder.DesktopDirectory)) { }

    static string UserFolder(Environment.SpecialFolder folder) =>
        Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    public Catalog(string roaming, string steam, Func<string, bool>? isRunning = null, string? definitionsDirectory = null,
        string? local = null, string? documents = null, string? profile = null, string? desktop = null)
    {
        this.isRunning = isRunning;
        apps = SettingsLoader.LoadApps(definitionsDirectory);
        roaming = Path.GetFullPath(roaming);
        steam = Path.GetFullPath(steam);
        var roots = new Dictionary<string, string>
        {
            ["Roaming"] = roaming,
            ["Steam"] = steam,
            ["Local"] = local ?? Path.GetFullPath("../Local", roaming),
            ["Documents"] = documents ?? Path.GetFullPath("../Documents", roaming)
        };
        custom = new CustomPaths(roots, profile, desktop);
        foreach (var app in apps.Values)
            mappings[app.Name] = BuildMappings(app, roots);
    }

    private static List<Mapping> BuildMappings(AppDefinition app, Dictionary<string, string> roots)
    {
        var rules = new List<Mapping>();
        foreach (var location in app.Locations)
        {
            var root = ResolveRoot(location, roots);
            if (root == null) continue;
            foreach (var rule in location.Files)
            {
                rules.Add(new(root, rule, new FilePattern(rule.Key)));
                if (rule.Companion != null)
                    rules.Add(new(root, rule, new FilePattern(rule.Key + rule.Companion), Companion: true));
            }
        }
        return rules;
    }

    private static string? ResolveRoot(ConfigLocation location, Dictionary<string, string> roots)
    {
        var relative = Native(location.Directory);
        if (location.Root == "SteamLibrary")
            return FindLibraryPath(roots["Steam"], relative, Directory.Exists);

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
                var info = new FileInfo(file.Path);
                if (info.Exists) files.Add(file with { Size = info.Length });
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
        foreach (var added in custom.Scan())
            if (seen.Add(added.Path)) files.Add(added);
        return files.OrderBy(f => f.App).ThenBy(f => f.Label).ToList();
    }

    static IEnumerable<string> Enumerate(FilePattern pattern, string folder, int index)
    {
        var part = pattern.Parts[index];
        if (part == FilePattern.ModToken)
        {
            foreach (var file in EnumerateMods(folder)) yield return file;
            yield break;
        }
        bool leaf = index == pattern.Parts.Length - 1;
        IEnumerable<string> names = part.Contains('{') ? Children(folder, !leaf) : [part];
        foreach (var name in names)
        {
            if (!SafeName(name) || !pattern.Matches(index, name)) continue;
            if (leaf) yield return name;
            else
                foreach (var rest in Enumerate(pattern, Path.Combine(folder, name), index + 1))
                    yield return name + "/" + rest;
        }
    }

    static IEnumerable<string> EnumerateMods(string folder, string prefix = "")
    {
        foreach (var name in Children(folder, directories: false))
            if (FilePattern.IsMod(name)) yield return prefix + name;

        foreach (var child in Children(folder, directories: true))
        {
            if (!SafeName(child) || prefix.Length + child.Length >= 512) continue;
            foreach (var file in EnumerateMods(Path.Combine(folder, child), prefix + child + "/"))
                yield return file;
        }
    }

    // Only the local definition selects a root. Archive keys have to match every segment.
    public Config? Resolve(string app, string key) =>
        CustomKey.IsCustom(app, key) ? custom.Preview(app, key) : Resolve(app, key, out _);

    Config? Resolve(string app, string key, out Mapping? matched)
    {
        matched = null;
        if (string.IsNullOrEmpty(app) || !mappings.TryGetValue(app, out var rules)) return null;
        if (key is not { Length: > 0 and <= 512 } || !SafeRelative(key)) return null;

        var parts = key.Split('/');
        var mapping = rules.FirstOrDefault(rule => MatchesKey(rule.Pattern, parts));
        if (mapping == null) return null;

        var path = ResolveFilePath(mapping, parts);
        if (path == null) return null;
        matched = mapping;
        return new Config(app, key, FormatLabel(mapping, parts), path, 0);
    }

    private static bool MatchesKey(FilePattern pattern, string[] parts)
    {
        if (!pattern.AcceptsLength(parts.Length)) return false;
        if (pattern.IsModTree && !FilePattern.IsMod(parts[^1])) return false;
        for (int i = 0; i < pattern.FixedCount; i++)
            if (!pattern.Matches(i, parts[i])) return false;
        return true;
    }

    private static string? ResolveFilePath(Mapping mapping, string[] parts)
    {
        var path = mapping.Root;
        for (int i = 0; i < parts.Length; i++)
        {
            path = Path.Combine(path, parts[i]);
            if (i >= mapping.Pattern.FixedCount || mapping.Pattern.Parts[i] != "{account}") continue;
            // Never create a Steam account directory from an archive.
            if (!PlainPath(path) || !Directory.Exists(path)) return null;
        }
        return PlainPath(path) && !Directory.Exists(path) ? path : null;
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
            var info = new FileInfo(backup.Path);
            if (info.Exists) result.Add(backup with { Size = info.Length });
        }
        return result;
    }
}
