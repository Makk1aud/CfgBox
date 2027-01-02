using System.Text.Json;

namespace CfgBox;

public sealed partial class Catalog
{
    static readonly Lazy<Dictionary<string, string[]>> Aliases = new(LoadAliases);

    static Dictionary<string, string[]> LoadAliases()
    {
        try { return SettingsLoader.Read<Dictionary<string, string[]>>("search.json"); }
        catch (Exception ex) when (Unavailable(ex) || ex is System.IO.InvalidDataException or JsonException)
        {
            // Search by display name still works if the optional alias list is missing.
            return [];
        }
    }

    static string SearchText(string value) =>
        new(value.Where(c => char.IsLetterOrDigit(c) || c == '+').ToArray());

    public static bool MatchesSearch(string app, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        var term = SearchText(query);
        if (term.Length == 0) return app.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
        bool Matches(string name) => SearchText(name).Contains(term, StringComparison.OrdinalIgnoreCase);
        if (Matches(app)) return true;
        var aliases = Aliases.Value.GetValueOrDefault(app);
        return aliases?.Any(alias => alias != null && Matches(alias)) == true;
    }
}
