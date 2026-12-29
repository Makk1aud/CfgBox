using System.IO;

namespace CfgBox;

internal static class ConfigFolders
{
    internal static string? Primary(IEnumerable<Config> files)
    {
        var available = files.Where(file => Path.IsPathFullyQualified(file.Path)).ToList();
        var detected = available.Where(file => !file.IsCustom)
            .Select(file => file.ConfigRoot ?? Path.GetDirectoryName(file.Path))
            .OfType<string>()
            .GroupBy(path => path, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .FirstOrDefault();
        if (detected != null) return detected.Key;

        var first = available.FirstOrDefault();
        if (first == null) return null;
        var folder = Path.GetDirectoryName(first.Path);
        if (first.FolderKey == null) return folder;
        foreach (var ch in CustomKey.Relative(first.Key))
            if (ch == '/' && folder != null) folder = Path.GetDirectoryName(folder);
        return folder;
    }
}
