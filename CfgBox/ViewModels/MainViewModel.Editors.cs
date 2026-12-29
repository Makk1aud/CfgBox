namespace CfgBox;

public sealed partial class MainViewModel
{
    List<DirectoryEntry> editors = [];
    List<object> editorItems = [];
    public bool IsManagement => Current == Page.Management;
    public RelayCommand Manage { get; }
    public ItemCommand<DirectoryEntry> OpenEntry { get; }

    async Task LoadEditors()
    {
        var local = await Task.Run(createCatalog);
        var entries = await Task.Run(() =>
        {
            var files = local.Scan().Where(f => !f.IsCustom && GameConfigEditor.Supports(f));
            var rows = ApplicationDirectory.Editors(GameConfigEditor.SupportedApps, files);
            foreach (var row in rows) row.Activity = local.ActivityLabel(row.Name);
            return rows;
        });
        await loadIcons(entries.Select(row => row.Name), false);
        catalog = local;
        editors = entries;
        Navigate(Page.Management, null);
        Filter();
        ScrollRequested?.Invoke(null);
    }

    void FilterEditors()
    {
        var matches = editors.Where(row => Catalog.MatchesSearch(row.Name, Query)).ToList();
        var rows = new List<object>();
        rows.AddRange(matches.Where(row => row.Found));
        ApplicationDirectory.AppendSupported(rows, matches.Where(row => !row.Found).ToList());
        editorItems = rows;
        Raise(nameof(VisibleItems));
    }

    string EditorCount => Query.Trim().Length == 0
        ? $"С настройками на этом ПК — {editors.Count(e => e.Found)} из {editors.Count}"
        : $"Найдено {editorItems.OfType<DirectoryEntry>().Count()} из {editors.Count}";

    async Task Activate(DirectoryEntry row)
    {
        if (IsExport && !row.Editor)
        {
            await Attach(new(row.Name, false));
            return;
        }
        if (!IsManagement || !editors.Contains(row)) return;
        if (ui.EditConfig(row.Name, row.Files)) await LoadEditors();
    }
}
