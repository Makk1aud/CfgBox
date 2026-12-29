using static CfgBox.DisplayFormat;

namespace CfgBox;

public sealed record FileListSnapshot(List<Config> Files, bool Incoming, HashSet<string> Existing,
    ImportStatus Imported, HashSet<(string App, string Key)> Selection, IEnumerable<string>? Supported = null);

public sealed class FileListViewModel : ObservableObject
{
    public List<ApplicationViewModel> Groups { get; private set; } = [];
    public List<object> Items { get; private set; } = [];
    // Materialize a stable snapshot only when an operation needs the files.
    public List<Config> Selected => Groups.SelectMany(group => group.Rows)
        .Where(row => row.Selected).Select(row => row.File).ToList();
    public string Summary { get; private set; } = "";
    public string CountText { get; private set; } = "";
    public string SelectLabel { get; private set; } = "";
    public bool HasSelection { get; private set; }
    public bool CanToggle => Groups.Any(g => g.Visible && g.Enabled);
    public RelayCommand ToggleAll { get; }
    public string Query { get; private set; } = "";
    List<DirectoryEntry> missing = [];
    List<DirectoryEntry> matching = [];
    int total;
    bool selectNext;
    public FileListViewModel() => ToggleAll = new(ToggleSelection, () => CanToggle);

    public HashSet<(string App, string Key)> SelectionKeys() =>
        Selected.Select(f => (f.App, f.Key)).ToHashSet();

    public void Load(FileListSnapshot snapshot, bool reset, string? expand = null)
    {
        var expanded = reset ? new HashSet<string>() : Groups.Where(g => g.Expanded).Select(g => g.Name).ToHashSet();
        if (expand != null) expanded.Add(expand);
        var groups = snapshot.Files.GroupBy(f => f.App)
            .OrderByDescending(g => g.Key == Catalog.CustomApp).ThenBy(g => g.Key).ToList();
        if (reset && snapshot.Incoming && groups.Count > 0)
        {
            var first = groups.FirstOrDefault(g => g.Any(f => f.Path.Length > 0)) ?? groups[0];
            expanded.Add(first.Key);
            foreach (var group in groups.Where(g => g.Any(f => f.IsCustom))) expanded.Add(group.Key);
        }
        missing = snapshot.Incoming ? [] : (snapshot.Supported ?? [])
            .Except(groups.Select(group => group.Key), StringComparer.OrdinalIgnoreCase)
            .Order().Select(name => new DirectoryEntry(name, false, [])).ToList();
        total = snapshot.Files.Count;
        Groups = groups.Select(g => new ApplicationViewModel(this, g.Key, g.ToList(),
            expanded.Contains(g.Key), snapshot)).ToList();
        Filter(Query);
    }

    public void Filter(string query)
    {
        Query = query.Trim();
        foreach (var group in Groups) group.Visible = Catalog.MatchesSearch(group.Name, Query);
        matching = missing.Where(row => Catalog.MatchesSearch(row.Name, Query)).ToList();
        int matches = Groups.Count(g => g.Visible);
        CountText = Query.Length > 0 ? $"Найдено {matches + matching.Count} из {Groups.Count + missing.Count}" :
            $"{Groups.Count} {Plural(Groups.Count, "приложение", "приложения", "приложений")}   ·   {total} {Plural(total, "файл", "файла", "файлов")}";
        Raise(nameof(CountText));
        RebuildRows();
        SelectionChanged();
        ToggleAll.Notify();
    }

    internal void RebuildRows()
    {
        var items = new List<object>();
        foreach (var group in Groups.Where(g => g.Visible))
        {
            items.Add(group);
            if (!group.Expanded) continue;
            items.AddRange(group.Rows);
            if (!group.Incoming) items.Add(new GroupFooter(group));
        }
        ApplicationDirectory.AppendSupported(items, matching);
        Items = items;
        Raise(nameof(Items));
    }

    void ToggleSelection()
    {
        foreach (var group in Groups.Where(g => g.Visible)) group.Select(selectNext, false);
        SelectionChanged();
    }

    internal void SelectionChanged()
    {
        int count = 0;
        int hidden = 0;
        long bytes = 0;
        selectNext = false;
        foreach (var group in Groups)
        {
            count += group.SelectedCount;
            bytes += group.SelectedBytes;
            if (!group.Visible) hidden += group.SelectedCount;
            else if (group.SelectedCount < group.Available) selectNext = true;
        }
        HasSelection = count > 0;
        Summary = $"Выбрано {count} из {total}    ·    {Size(bytes)}";
        if (hidden > 0) Summary += $"    ·    Скрыто {hidden}";
        SelectLabel = !selectNext && CanToggle ? "Снять выбор" : Query.Length > 0 ? "Выбрать найденное" : "Выбрать всё";
        Raise(nameof(SelectLabel));
        Raise(nameof(Summary));
        Raise(nameof(HasSelection));
    }
}
