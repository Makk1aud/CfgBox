namespace CfgBox;

// Results belong to the currently opened archive, including successive partial imports.
public sealed class ImportStatus
{
    readonly HashSet<(string App, string Key)> imported = [];

    public void Record(IEnumerable<Config> files)
    {
        foreach (var file in files) imported.Add((file.App, file.Key));
    }

    public bool Contains(Config file) => imported.Contains((file.App, file.Key));

    public string Label(IEnumerable<Config> group)
    {
        int count = 0, total = 0;
        foreach (var file in group)
        {
            total++;
            if (Contains(file)) count++;
        }
        if (count == 0) return "";
        return count == total ? "Импортировано" : $"Импортировано {count} из {total}";
    }

    public void Clear() => imported.Clear();
}
