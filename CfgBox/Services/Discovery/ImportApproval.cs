using System.IO;

namespace CfgBox;

// Store the selection by value. Future changes to the folder picker must never redirect it.
public sealed class ImportApproval
{
    readonly HashSet<Config> confirmed = [];
    readonly BuiltInDiscovery builtIn;
    readonly CustomPaths custom;

    internal ImportApproval(IEnumerable<Config> files, BuiltInDiscovery builtIn, CustomPaths custom)
    {
        this.builtIn = builtIn;
        this.custom = custom;
        foreach (var file in files)
        {
            if (file.IsCustom && !custom.MatchesPreview(file))
                throw new InvalidDataException($"Проверьте путь для {file.Key}.");
            confirmed.Add(file);
        }
    }

    public Config? Resolve(Config file)
    {
        if (!confirmed.Contains(file)) return null;
        if (file.IsCustom) return custom.Allowed(file.Path) ? file : null;
        var local = builtIn.Resolve(file.App, file.Key);
        return string.Equals(local?.Path, file.Path, StringComparison.OrdinalIgnoreCase) ? local : null;
    }
}
