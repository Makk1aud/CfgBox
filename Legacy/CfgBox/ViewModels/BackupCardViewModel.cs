namespace CfgBox;

public sealed class BackupCardViewModel : ObservableObject
{
    public sealed record FileRow(string Label, string Key, string Size);
    public sealed record AppGroup(string Name, IEnumerable<FileRow> Files);

    public string Path { get; }
    public string[] Apps { get; }
    public string Heading { get; }
    public string Metadata { get; }
    public string? Error { get; }
    public string SummaryName { get; }
    public bool HasError => Error != null;
    public bool MultipleApps => Apps.Length > 1;
    public IEnumerable<AppGroup> Groups { get; }
    public RelayCommand Restore { get; }
    public RelayCommand Delete { get; }
    public RelayCommand Toggle { get; }
    public string ToggleHint => IsExpanded ? "Свернуть" : "Показать содержимое";
    public string ToggleName => $"{ToggleHint} — {stamp}";
    readonly string stamp;
    bool expanded;
    public bool IsExpanded
    {
        get => expanded;
        private set
        {
            if (!Set(ref expanded, value)) return;
            Raise(nameof(ToggleHint));
            Raise(nameof(ToggleName));
        }
    }

    internal BackupCardViewModel(BackupInfo backup, bool expanded, RelayCommand restore, RelayCommand delete)
    {
        this.expanded = expanded;
        Restore = restore;
        Delete = delete;
        Toggle = new RelayCommand(() => IsExpanded = !IsExpanded);
        Path = backup.Path;
        Apps = backup.Files.Select(f => f.App).Distinct().ToArray();
        Groups = backup.Files.GroupBy(f => f.App).Select(group => new AppGroup(group.Key,
            group.Select(f => new FileRow(f.Label, f.Key, DisplayFormat.Size(f.Size)))));
        if (backup.Error != null) Error = System.IO.Path.GetFileName(Path) + "\n" + backup.Error;
        Heading = HasError ? "Не удалось прочитать состав копии" : string.Join(", ", Apps);
        stamp = backup.ModifiedUtc.ToLocalTime().ToString("dd.MM.yyyy   HH:mm:ss");
        SummaryName = $"{Heading}, {stamp}";
        int amount = backup.Files.Count;
        var count = HasError ? "" : $"{amount} {DisplayFormat.Plural(amount, "файл", "файла", "файлов")}   ·   ";
        Metadata = $"{stamp}   ·   {count}{DisplayFormat.Size(backup.Size)}";
    }
}
