using System.Text.RegularExpressions;

namespace CfgBox;

// Only named placeholders have special meaning. Neither JSON nor archives supply regular expressions.
internal sealed class FilePattern
{
    internal string[] Parts { get; }
    readonly Regex? filename;

    internal FilePattern(string key)
    {
        Parts = key.Split('/');
        var leaf = Parts[^1];
        if (!leaf.Contains('{')) return;
        var expression = Regex.Escape(leaf)
            .Replace(@"\{number}", "[0-9]+")
            .Replace(@"\{name}", "[^/]+");
        filename = new Regex(@"\A" + expression + @"\z",
            RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal static bool Valid(ConfigRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Label)) return false;
        if (!IsValidKey(rule.Key)) return false;
        if (!IsValidCompanion(rule)) return false;

        var parts = rule.Key.Split('/');
        return parts[..^1].All(IsFolderPattern) && IsFileNamePattern(parts[^1]);
    }

    static bool IsValidKey(string key) => Catalog.SafeRelative(key) && key.Length <= 512;

    static bool IsValidCompanion(ConfigRule rule)
    {
        var suffix = rule.Companion;
        if (suffix == null) return true;
        if (string.IsNullOrWhiteSpace(rule.CompanionLabel)) return false;
        if (!suffix.StartsWith('.') || suffix.Contains('/')) return false;
        return Catalog.SafeRelative(rule.Key + suffix);
    }

    static bool IsFolderPattern(string part) =>
        part is "{profile}" or "{account}" || HasNoBraces(part);

    static bool IsFileNamePattern(string file)
    {
        var literal = file.Replace("{number}", "").Replace("{name}", "");
        return literal.Length > 0 && HasNoBraces(literal);
    }

    static bool HasNoBraces(string value) => value.IndexOfAny(['{', '}']) < 0;

    static bool IsAccountId(string value) =>
        value.Length is > 0 and <= 10 && value.All(char.IsAsciiDigit) && uint.TryParse(value, out _);

    internal bool Matches(int index, string part)
    {
        if (index == Parts.Length - 1 && filename != null) return filename.IsMatch(part);
        return Parts[index] switch
        {
            "{profile}" => true,
            "{account}" => IsAccountId(part),
            var literal => literal == part
        };
    }
}
