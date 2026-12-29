using System.Globalization;
using System.IO;

namespace CfgBox;

public sealed class GameSetting
{
    internal sealed record Rule(string Label, decimal Min, decimal Max, bool Integer = false,
        decimal[]? Values = null, decimal? Recommended = null);
    readonly Rule rule;
    internal int Index { get; }
    internal string Original { get; }
    public string Key { get; }
    public string Value { get; set; }
    public string Label => rule.Label;
    public bool IsSwitch => rule is { Integer: true, Min: 0, Max: 1 };
    public string Hint => IsSwitch ? "0 — выкл., 1 — вкл." : AllowedValues;
    string AllowedValues => rule.Values == null ? $"От {rule.Min} до {rule.Max}"
        : "Варианты — " + string.Join(" / ", rule.Values);

    internal string? Recommended => rule.Recommended?.ToString(CultureInfo.InvariantCulture);

    internal bool MatchesRecommendation(string value) =>
        decimal.TryParse(value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var current) && current == rule.Recommended;

    internal GameSetting(string key, string value, int index, Rule rule)
    {
        Key = key;
        Value = Original = value;
        Index = index;
        this.rule = rule;
    }

    internal string Validated()
    {
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        var input = Value.Trim().Replace(',', '.');
        if (input.Length > 20 || !decimal.TryParse(input, style, CultureInfo.InvariantCulture, out var number))
            throw new InvalidDataException($"«{Label}» — введите число.");
        if (rule.Integer && !decimal.IsInteger(number))
            throw new InvalidDataException($"«{Label}» — требуется целое число.");
        if (rule.Values != null && !rule.Values.Contains(number))
            throw new InvalidDataException($"«{Label}» — {Hint}.");
        if (number < rule.Min || number > rule.Max)
            throw new InvalidDataException($"«{Label}» — {Hint}.");
        return number.ToString("0.####################", CultureInfo.InvariantCulture);
    }
}
