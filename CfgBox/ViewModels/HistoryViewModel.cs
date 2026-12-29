using System.IO;

namespace CfgBox;

public sealed class HistoryViewModel : ObservableObject
{
    readonly Func<string, Task> open;
    readonly Func<BackupInfo, bool> confirmDelete;
    readonly Action<Exception> onError;
    readonly IBackupStore storage;

    public HistoryViewModel(Func<string, Task> open, Func<BackupInfo, bool> confirmDelete,
        Action<Exception> onError, Func<Catalog> createCatalog, Func<string> backupDirectory)
        : this(open, confirmDelete, onError, new BackupStore(createCatalog, backupDirectory)) { }

    internal HistoryViewModel(Func<string, Task> open, Func<BackupInfo, bool> confirmDelete,
        Action<Exception> onError, IBackupStore storage)
    {
        this.open = open;
        this.confirmDelete = confirmDelete;
        this.onError = onError;
        this.storage = storage;
    }

    bool busy;
    public bool IsBusy
    {
        get => busy;
        private set
        {
            if (!Set(ref busy, value)) return;
            foreach (var item in Cards)
            {
                item.Delete.Notify();
                item.Restore.Notify();
            }
        }
    }

    public event Action? Changed;
    public IReadOnlyList<BackupInfo> Backups { get; private set; } = [];
    public IReadOnlyList<BackupCardViewModel> Cards { get; private set; } = [];
    public string CountText => $"{Backups.Count} {DisplayFormat.Plural(Backups.Count, "копия", "копии", "копий")}   ·   {DisplayFormat.Size(Backups.Sum(b => b.Size))}";

    public async Task<bool> LoadAsync()
    {
        if (IsBusy) return false;
        try
        {
            IsBusy = true;
            await RefreshAsync();
            return true;
        }
        catch (Exception ex)
        {
            onError(ex);
            return false;
        }
        finally { IsBusy = false; }
    }

    async Task RefreshAsync()
    {
        var backups = await Task.Run(storage.List);
        var expanded = Cards.Where(c => c.IsExpanded).Select(c => c.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cards = backups.Select(backup => new BackupCardViewModel(
            backup, expanded.Contains(backup.Path),
            new RelayCommand(() => open(backup.Path), () => !IsBusy && backup.Error == null),
            new RelayCommand(() => DeleteAsync(backup), () => !IsBusy))).ToList();

        Backups = backups;
        Cards = cards;
        Raise(nameof(Backups));
        Raise(nameof(Cards));
        Raise(nameof(CountText));
    }

    async Task DeleteAsync(BackupInfo backup)
    {
        if (IsBusy) return;
        try
        {
            IsBusy = true;
            if (!confirmDelete(backup)) return;
            await Task.Run(() => storage.Delete(backup));
            await RefreshAsync();
            IsBusy = false;
            Changed?.Invoke();
        }
        catch (Exception ex) { onError(ex); }
        finally { IsBusy = false; }
    }

    public static string DeleteMessage(BackupInfo backup)
    {
        var apps = string.Join(", ", backup.Files.Select(f => f.App).Distinct());
        return $"{apps}\n{backup.ModifiedUtc.ToLocalTime():dd.MM.yyyy HH:mm:ss}   ·   {DisplayFormat.Size(backup.Size)}\n" +
            $"{Path.GetFileName(backup.Path)}\n\nТекущие настройки приложений останутся на месте.";
    }
}
