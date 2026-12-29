using System.IO;

namespace CfgBox;

public enum Page { Export, Import, History, Management, Presets }

public sealed partial class MainViewModel : ObservableObject
{
    readonly IUserInteraction ui;
    readonly Func<Catalog> createCatalog;
    readonly Func<IEnumerable<string>, bool, Task> loadIcons;
    readonly ImportStatus imported = new();
    Catalog? catalog;
    string? archive;
    bool running;
    bool checking;
    string query = "";
    string empty = "";
    IReadOnlyList<BackupCardViewModel> backups = [];
    public IEnumerable<object> VisibleItems => IsManagement ? editorItems : IsHistory ? backups : Files.Items;
    readonly Func<string> backupDirectory;
    string BackupDir => backupDirectory();
    public Page Current { get; private set; }
    public bool IsPresets => Current == Page.Presets;
    public PresetLibraryViewModel Library { get; } = new(new BundledPresetSource(), new ServerPresetSource());
    public RelayCommand Presets { get; }

    async Task LoadPresets()
    {
        var files = await Task.Run(() => createCatalog().Scan());
        await Library.LoadAsync(files);
        await loadIcons(Library.Apps.Select(app => app.Name), false);
        Navigate(Page.Presets, null);
    }

    public bool IsHistory => Current == Page.History;
    public bool IsImport => Current == Page.Import;
    public bool IsExport => Current == Page.Export;
    public bool IsBusy => running || History.IsBusy;
    public bool Ready => !IsBusy;
    public string Title => Current switch
    {
        Page.Presets => "Пользовательские конфиги",
        Page.Management => "Управление конфигами",
        Page.Export => "Экспорт настроек",
        Page.Import => "Импорт настроек",
        _ => "Резервные копии"
    };
    public string Hint => IsPresets ? "Выберите приложение и набор настроек для просмотра" :
        IsManagement ? "Выберите игру, чтобы изменить её настройки" :
        IsHistory ? "Сохранённые версии" : Path.GetFileName(archive) ?? "Локальные настройки";
    public string? HintPath => IsPresets ? null : IsHistory ? BackupDir : archive;
    public string SecondaryLabel => IsImport ? "Другой архив" : "Обновить";
    public string ActionLabel => IsImport ? "Импортировать" : "Создать архив";
    public string Note => IsImport ? "Перед заменой сохраним копию текущих файлов." : "Архив ZIP без шифрования.";
    public FileListViewModel Files { get; } = new();
    public HistoryViewModel History { get; }
    public string CountText => IsManagement ? EditorCount : IsHistory ? HistoryCount : Files.CountText;
    string HistoryCount => Query.Trim().Length == 0 ? History.CountText : $"Найдено {backups.Count} из {History.Backups.Count}";
    public string EmptyText => IsManagement ? (editorItems.Count == 0 ? "Приложения не найдены" : "") :
        IsHistory ? HistoryEmpty : Files.Items.Count == 0 ? empty : "";
    string HistoryEmpty => History.Backups.Count == 0
        ? "Здесь появятся исходные файлы после первой замены или удаления настроек."
        : backups.Count == 0 ? "Копий с этим приложением нет" : "";
    public string Query
    {
        get => query;
        set
        {
            if (!Set(ref query, value)) return;
            Filter();
            ScrollRequested?.Invoke(null);
        }
    }

    public event Action<string?>? ScrollRequested;
    public RelayCommand Scan { get; }
    public RelayCommand Open { get; }
    public RelayCommand Backups { get; }
    public RelayCommand Secondary { get; }
    public RelayCommand Transfer { get; }
    public RelayCommand Add { get; }
    public ItemCommand<string> AddFiles { get; }
    public ItemCommand<string> AddFolder { get; }
    public ItemCommand<Config> Choose { get; }
    public ItemCommand<IEnumerable<Config>> RevealFolder { get; }
    public ItemCommand<Config> Reveal { get; }
    public ItemCommand<Config> Forget { get; }
    public ItemCommand<Config> ForgetFolder { get; }
    public ItemCommand<Config> Delete { get; }
    public ItemCommand<ApplicationViewModel> DeleteAll { get; }

    public MainViewModel(IUserInteraction ui, Func<Catalog> createCatalog,
        Func<IEnumerable<string>, bool, Task> loadIcons, Func<string>? backupDirectory = null)
    {
        this.ui = ui;
        this.createCatalog = createCatalog;
        this.loadIcons = loadIcons;
        this.backupDirectory = backupDirectory ?? (() => SettingsLoader.BackupDirectory);
        History = new(path => RunAsync(() => OpenArchive(path)), ConfirmBackupDeletion, Error, createCatalog, this.backupDirectory);
        History.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(History.IsBusy)) BusyChanged(); };
        History.Changed += RefreshBackupCards;
        EditFromExport = new(name => RunAsync(() => EditExportAsync(name)));
        Presets = new(() => RunAsync(LoadPresets));
        Manage = new(() => RunAsync(LoadEditors));
        OpenEntry = new(row => RunAsync(() => Activate(row)));
        Scan = new(() => RunAsync(ScanAsync));
        Open = new(() => RunAsync(PickArchive));
        Backups = new(() => RunAsync(LoadHistory));
        Secondary = new(() => CurrentCommand.ExecuteAsync(null));
        Transfer = new(() => RunAsync(TransferFiles), () => Files.HasSelection && (IsExport || IsImport));
        Files.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Files.HasSelection)) Transfer.Notify();
            if (IsHistory) return;
            if (e.PropertyName == nameof(Files.Items)) Raise(nameof(VisibleItems));
            if (e.PropertyName == nameof(Files.CountText)) Raise(nameof(CountText));
        };
        Add = new(() => RunAsync(ChooseApplication));
        AddFiles = new(name => RunAsync(() => Attach(new(name, false))));
        AddFolder = new(name => RunAsync(() => Attach(new(name, true))));
        Choose = new(file => RunAsync(() => ChangeDestination(file)));
        RevealFolder = new(files =>
        {
            if (ConfigFolders.Primary(files) is { } folder) ui.Reveal(folder);
        });
        Reveal = new(file => ui.Reveal(file.Path));
        Forget = new(file => RunAsync(() => RemoveEntry(file, false)));
        ForgetFolder = new(file => RunAsync(() => RemoveEntry(file, true)));
        Delete = new(file => RunAsync(() => DeleteSettings(file.App, [file], true)));
        DeleteAll = new(group => RunAsync(() => DeleteSettings(group.Name, group.Detected, false)));
    }

    RelayCommand CurrentCommand => Current switch
    {
        Page.Presets => Presets,
        Page.Management => Manage,
        Page.History => Backups,
        Page.Import => Open,
        _ => Scan
    };

    void BusyChanged()
    {
        Raise(nameof(IsBusy));
        Raise(nameof(Ready));
    }

    void Error(Exception ex) => ui.Ask("Не удалось выполнить операцию", ex.Message);

    async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        running = true;
        BusyChanged();
        try { await operation(); }
        catch (Exception ex) { Error(ex); }
        finally
        {
            running = false;
            BusyChanged();
        }
    }

    bool ConfirmBackupDeletion(BackupInfo backup) =>
        ui.Ask("Удалить резервную копию?", HistoryViewModel.DeleteMessage(backup), "Удалить копию",
            destructive: true, warning: "Восстановить удалённую копию будет невозможно.");

    async Task LoadHistory()
    {
        if (!await History.LoadAsync()) return;
        await loadIcons(History.Backups.SelectMany(b => b.Files).Select(f => f.App), false);
        Navigate(Page.History, null);
        RefreshBackupCards();
    }

    void RefreshBackupCards()
    {
        if (IsHistory) Filter();
    }

    bool MatchesBackup(IEnumerable<string> apps) =>
        string.IsNullOrWhiteSpace(Query) || apps.Any(name => Catalog.MatchesSearch(name, Query));

    void Filter()
    {
        if (IsManagement) FilterEditors();
        else if (IsHistory)
        {
            backups = History.Cards.Where(card => MatchesBackup(card.Apps)).ToArray();
            Raise(nameof(VisibleItems));
        }
        else Files.Filter(Query);
        Raise(nameof(CountText));
        Raise(nameof(EmptyText));
    }

    void Navigate(Page page, string? source)
    {
        if (Current != page || source != archive) query = "";
        Current = page;
        archive = source;
        Raise(string.Empty);
        Transfer.Notify();
    }

    bool ShouldRefreshActivity => !checking && Ready && !IsHistory && !IsPresets;

    public async Task RefreshActivity()
    {
        if (!ShouldRefreshActivity || catalog is not { } local) return;
        checking = true;
        var groups = Files.Groups;
        var rows = editors;
        var management = IsManagement;
        try
        {
            if (management)
            {
                var labels = await Task.Run(() => rows.Select(row => local.ActivityLabel(row.Name)).ToArray());
                for (int i = 0; i < rows.Count; i++) rows[i].Activity = labels[i];
                return;
            }
            var states = await Task.Run(() => groups.ToDictionary(g => g.Name, g => local.ActivityLabel(g.Name)));
            foreach (var group in groups) group.Activity = states[group.Name];
        }
        catch (Exception ex) { Error(ex); }
        finally { checking = false; }
    }
}
