namespace CfgBox;

public sealed record GroupFooter(ApplicationViewModel Group)
{
    public bool Last => true;
}

public sealed class ApplicationViewModel : ObservableObject
{
    readonly FileListViewModel owner;
    string activity = "";
    bool batch;
    int count;
    public string Name { get; }
    public bool Incoming { get; }
    public bool Expanded { get; private set; }
    public bool Visible { get; internal set; } = true;
    public List<FileRowViewModel> Rows { get; }
    public List<Config> Detected { get; }
    public string Size { get; }
    public string Result { get; }
    public int Available { get; }
    public bool Enabled => Available > 0;
    public bool Highlight => count > 0;
    public bool HasDetected => Detected.Count > 0;
    public string DeleteLabel => DeletionPrompt.Label(Detected, false);
    public string CountText => Enabled ? $"{count} из {Rows.Count}" : "Недоступно";
    public string? Hint => Available == Rows.Count ? null : $"Недоступно файлов — {Rows.Count - Available}";
    public string Activity
    {
        get => activity;
        set => Set(ref activity, value.Length == 0 ? "" : "●  " + value);
    }
    public RelayCommand Expand { get; }
    public bool? All
    {
        get => count == 0 ? false : count == Available ? true : null;
        set => Select(value == true);
    }

    internal ApplicationViewModel(FileListViewModel owner, string name, List<Config> files,
        bool expanded, FileListSnapshot snapshot)
    {
        this.owner = owner;
        Name = name;
        Expanded = expanded;
        Incoming = snapshot.Incoming;
        Detected = files.Where(f => !f.IsCustom).ToList();
        Rows = files.Select(f => new FileRowViewModel(this, f, snapshot.Existing.Contains(f.Path),
            snapshot.Imported.Contains(f), snapshot.Selection.Contains((f.App, f.Key)))).ToList();
        Rows[^1].Last = Incoming;
        Available = Rows.Count(r => r.Available);
        count = Rows.Count(r => r.Selected);
        Size = DisplayFormat.Size(files.Sum(f => f.Size));
        var result = snapshot.Imported.Label(files);
        Result = !Incoming || result.Length == 0 ? "" : "✓  " + result;
        Expand = new(ToggleExpansion);
    }

    void ToggleExpansion()
    {
        Expanded = !Expanded;
        Raise(nameof(Expanded));
        owner.RebuildRows();
    }

    internal void Select(bool selected, bool notify = true)
    {
        batch = true;
        foreach (var row in Rows) row.Selected = selected;
        batch = false;
        SelectionChanged(notify);
    }

    internal void SelectionChanged(bool notify = true)
    {
        if (batch) return;
        count = Rows.Count(r => r.Selected);
        Raise(nameof(All));
        Raise(nameof(Highlight));
        Raise(nameof(CountText));
        if (notify) owner.SelectionChanged();
    }
}
