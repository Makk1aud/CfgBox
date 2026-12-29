using System.IO;

namespace CfgBox;

internal sealed record EditorDefinition(string[] Files, string Format, string[] Rules);

internal sealed class EditorProfiles
{
    readonly Dictionary<string, Profile[]> apps;
    internal IReadOnlyList<string> SupportedApps { get; }

    internal sealed record Profile(FilePattern[] Files, IConfigFormat Format,
        Lazy<IReadOnlyDictionary<string, FieldRule>> Rules)
    {
        internal bool Matches(string name) => Files.Any(pattern => pattern.Matches(0, name));
    }

    internal EditorProfiles(Dictionary<string, EditorDefinition[]> definitions,
        IReadOnlyDictionary<string, IConfigFormat> formats,
        Func<string, Dictionary<string, FieldRule>> read)
    {
        apps = definitions.ToDictionary(entry => entry.Key, entry => entry.Value
            .Select(def => Create(def, formats, read)).ToArray());
        SupportedApps = apps.Keys.ToArray();
    }

    static Profile Create(EditorDefinition def, IReadOnlyDictionary<string, IConfigFormat> formats,
        Func<string, Dictionary<string, FieldRule>> read)
    {
        if (!formats.TryGetValue(def.Format, out var format))
            throw new InvalidDataException($"Неизвестный формат редактора: {def.Format}");
        if (def.Files.Length == 0 || def.Rules.Length == 0)
            throw new InvalidDataException("Пустой профиль редактора.");
        if (def.Files.Any(name => !DiscoveryPaths.SafeName(name)))
            throw new InvalidDataException("Профиль должен задавать имена файлов без пути.");
        var patterns = def.Files.Select(name => new FilePattern(name)).ToArray();
        return new(patterns, format, new(() => Merge(def.Rules, read)));
    }

    // Later layers override individual fields without changing the shared definitions.
    static IReadOnlyDictionary<string, FieldRule> Merge(string[] sources, Func<string, Dictionary<string, FieldRule>> read)
    {
        var fields = new Dictionary<string, FieldRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            if (!DiscoveryPaths.SafeName(source) || !source.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Недопустимый файл правил: {source}");
            foreach (var (key, rule) in read(source))
            {
                if (!ValidRule(rule))
                    throw new InvalidDataException($"Некорректное поле: {key}");
                fields[key] = rule;
            }
        }
        return fields;
    }

    static bool ValidRule(FieldRule? rule)
    {
        if (rule == null || string.IsNullOrWhiteSpace(rule.Label) || rule.Min > rule.Max) return false;
        bool InRange(decimal value) => value >= rule.Min && value <= rule.Max &&
            (!rule.Integer || decimal.IsInteger(value));
        if (rule.Options is { } choices)
        {
            if (choices.Count == 0 || choices.Values.Any(string.IsNullOrWhiteSpace)) return false;
            if (!choices.Keys.All(InRange)) return false;
        }
        if (rule.Recommended is not { } target) return true;
        return InRange(target) && (rule.Options == null || rule.Options.ContainsKey(target));
    }

    internal Profile? Find(Config file)
    {
        if (file.IsCustom || !apps.TryGetValue(file.App, out var profiles)) return null;
        var name = Path.GetFileName(file.Key);
        return profiles.FirstOrDefault(profile => profile.Matches(name));
    }
}
