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
        if (string.IsNullOrWhiteSpace(rule.Label) || !Catalog.SafeRelative(rule.Key) || rule.Key.Length > 512)
            return false;
        if (rule.Companion != null &&
            (!rule.Companion.StartsWith('.') || rule.Companion.Contains('/') ||
             !Catalog.SafeRelative(rule.Key + rule.Companion) || string.IsNullOrWhiteSpace(rule.CompanionLabel)))
            return false;

        var parts = rule.Key.Split('/');
        foreach (var part in parts[..^1])
            if (part is not ("{profile}" or "{account}") && part.IndexOfAny(['{','}']) >= 0)
                return false;
        var fixedPart = parts[^1].Replace("{number}", "").Replace("{name}", "");
        return fixedPart.Length > 0 && fixedPart.IndexOfAny(['{','}']) < 0;
    }

    internal bool Matches(int index, string part)
    {
        if (index == Parts.Length - 1 && filename != null) return filename.IsMatch(part);
        return Parts[index] switch
        {
            "{profile}" => true,
            "{account}" => part.Length is > 0 and <= 10 && part.All(char.IsAsciiDigit) && uint.TryParse(part, out _),
            var literal => literal == part
        };
    }
}
