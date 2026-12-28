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
        Environment.SpecialFolderOption.DoNotVerify), FindSteam()) { }

    public Catalog(string roaming, string steam, Func<string, bool>? isRunning = null, string? definitionsDirectory = null)
    {
        this.isRunning = isRunning;
        apps = SettingsLoader.LoadApps(definitionsDirectory);
        roaming = Path.GetFullPath(roaming);
        steam = Path.GetFullPath(steam);
        foreach (var app in apps.Values)
        {
            var rules = mappings[app.Name] = [];
            foreach (var location in app.Locations)
            {
                var relative = Native(location.Directory);
                string? root = location.Root switch
                {
                    "Roaming" => Path.Combine(roaming, relative),
                    "Steam" => Path.Combine(steam, relative),
                    "SteamLibrary" => FindLibraryPath(steam, relative, Directory.Exists),
                    _ => null
                };
                if (root == null) continue;
                foreach (var rule in location.Files)
                {
                    rules.Add(new(root, rule, new FilePattern(rule.Key)));
                    if (rule.Companion != null)
                        rules.Add(new(root, rule, new FilePattern(rule.Key + rule.Companion), true));
                }
            }
        }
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
        return files.OrderBy(f => f.App).ThenBy(f => f.Label).ToList();
    }

    static IEnumerable<string> Enumerate(FilePattern pattern, string folder, int index)
    {
        var part = pattern.Parts[index];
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

    // Only the local definition selects a root. Archive keys have to match every segment.
    public Config? Resolve(string app, string key) => Resolve(app, key, out _);

    Config? Resolve(string app, string key, out Mapping? matched)
    {
        matched = null;
        if (string.IsNullOrEmpty(app) || string.IsNullOrEmpty(key) || key.Length > 512 ||
            !mappings.TryGetValue(app, out var rules) || !SafeRelative(key)) return null;
        var parts = key.Split('/');
        foreach (var rule in rules)
        {
            var pattern = rule.Pattern;
            if (pattern.Parts.Length != parts.Length ||
                !parts.Select((part, i) => pattern.Matches(i, part)).All(ok => ok)) continue;

            var path = rule.Root;
            var label = rule.Companion ? rule.Rule.CompanionLabel! : rule.Rule.Label;
            for (int i = 0; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
                var token = pattern.Parts[i];
                if (token == "{account}" && (!PlainPath(path) || !Directory.Exists(path))) return null;
                if (token is "{account}" or "{profile}") label = label.Replace(token, parts[i]);
            }
            if (!PlainPath(path) || Directory.Exists(path)) return null;
            matched = rule;
            return new Config(app, key, $"{label} · {parts[^1]}", path, 0);
        }
        return null;
    }

    internal List<Config> DeletionFiles(IReadOnlyList<Config> files)
    {
        var result = files.ToList();
        foreach (var file in files)
        {
            Resolve(file.App, file.Key, out var match);
            if (match is not { Companion: false, Rule.Companion: { } suffix }) continue;
            var backup = Resolve(file.App, file.Key + suffix, out var companion);
            if (backup == null || companion?.Companion != true || companion.Rule != match.Rule)
                throw new IOException($"Не удалось проверить резервный файл для {file.Label}.");
            var info = new FileInfo(backup.Path);
            if (info.Exists) result.Add(backup with { Size = info.Length });
        }
        return result;
    }
}
