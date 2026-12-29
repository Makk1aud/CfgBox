using System.Text;
using System.Text.RegularExpressions;

namespace CfgBox;

internal interface IConfigFormat
{
    IReadOnlyList<ConfigField> Read(string text, IReadOnlyDictionary<string, FieldRule> rules);
    string Apply(string text, IEnumerable<ConfigField> fields);
}

internal sealed class NumericAssignmentFormat : IConfigFormat
{
    // Match standalone numeric settings only. Bindings, compound commands and comments stay intact.
    static readonly Regex Field = new(
        """^\uFEFF?[ \t]*("?)([\w.]+)\1[ \t]+("?)(-?\d+(?:\.\d+)?)\3[ \t]*(?://[^\r\n]*)?\r?$""",
        RegexOptions.Multiline, TimeSpan.FromSeconds(1));

    public IReadOnlyList<ConfigField> Read(string text,
        IReadOnlyDictionary<string, FieldRule> rules)
    {
        var found = new Dictionary<string, ConfigField>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in Field.Matches(text))
        {
            var key = match.Groups[2].Value;
            if (!rules.TryGetValue(key, out var rule)) continue;
            var value = match.Groups[4];
            found[key] = new ConfigField(key, value.Value, value.Index, rule);
        }
        return found.Values.ToArray();
    }

    public string Apply(string text, IEnumerable<ConfigField> settings)
    {
        var result = new StringBuilder(text);
        foreach (var field in settings.Where(f => f.Value != f.Original).OrderByDescending(f => f.Index))
        {
            result.Remove(field.Index, field.Original.Length);
            result.Insert(field.Index, field.Validated());
        }
        return result.ToString();
    }
}
