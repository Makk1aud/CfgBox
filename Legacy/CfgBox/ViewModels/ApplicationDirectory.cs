namespace CfgBox;

public sealed record DirectoryHeading(string Text);

public sealed class DirectoryEntry(string name, bool editor, List<Config> files) : ObservableObject
{
    string activity = "";
    public string Name => name;
    public bool Editor => editor;
    public List<Config> Files => files;
    public bool Found => Files.Count > 0;
    public string Status => Found ? "Настроить  ›" : Editor ? "Как начать  ›" : "＋ Добавить файлы";
    public string Activity
    {
        get => activity;
        set => Set(ref activity, value);
    }
}

internal static class ApplicationDirectory
{
    internal static List<DirectoryEntry> Editors(IEnumerable<string> names, IEnumerable<Config> supported)
    {
        var byApp = supported.ToLookup(file => file.App);
        return names.Order().Select(name => new DirectoryEntry(name, true, byApp[name].ToList())).ToList();
    }

    internal static void AppendSupported(List<object> items, ICollection<DirectoryEntry> missing)
    {
        if (missing.Count == 0) return;
        items.Add(new DirectoryHeading($"Поддерживаемые приложения  ·  {missing.Count}"));
        items.AddRange(missing);
    }
}
