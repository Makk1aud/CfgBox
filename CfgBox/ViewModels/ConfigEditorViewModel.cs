namespace CfgBox;

internal sealed class SettingRow(GameSetting setting, Action edited) : ObservableObject
{
    readonly string original = setting.Value;
    public string Label => setting.Label;
    public string Hint => setting.Hint;
    public string Key => setting.Key;
    public bool IsSwitch => setting.IsSwitch;
    public bool Changed => original != Value;

    public string Value
    {
        get => setting.Value;
        set
        {
            if (value == setting.Value) return;
            setting.Value = value;
            Raise();
            Raise(nameof(Enabled));
            Raise(nameof(Changed));
            edited();
        }
    }

    public bool Enabled
    {
        get => decimal.TryParse(Value, System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out var n) && n == 1;
        set => Value = value ? "1" : "0";
    }
}

internal sealed class ConfigEditorViewModel : ObservableObject
{
    readonly Func<bool> discard;
    readonly Func<Config, string, bool> confirm;
    GameConfigEditor? editor;

    public string App { get; }
    public Config[] Files { get; }
    public bool CanSelect => Ready && Files.Length > 0;
    public Config? Current { get; private set; }
    public SettingRow[] Rows { get; private set; } = [];
    public bool Saved { get; private set; }
    public bool Ready { get; private set; } = true;
    public bool Dirty => Rows.Any(row => row.Changed);
    public string Message { get; private set; } = "";
    public bool Error { get; private set; }
    public RelayCommand Save { get; }
    public ItemCommand<Config> SelectFile { get; }

    internal ConfigEditorViewModel(string app, List<Config> files,
        Func<bool> discard, Func<Config, string, bool> confirm)
    {
        App = app;
        this.discard = discard;
        this.confirm = confirm;
        Files = files.Where(f => f.App == app && !f.IsCustom && GameConfigEditor.Supports(f)).ToArray();
        Save = new(SaveAsync, () => Ready && Dirty);
        SelectFile = new(SelectAsync);
        if (Files.Length == 0)
            Message = "Нет файлов для редактирования. Запустите игру, сохраните настройки и обновите список.";
    }

    void Refresh()
    {
        Raise(string.Empty);
        Save.Notify();
    }

    void Edited()
    {
        Message = "";
        Error = false;
        Raise(nameof(Message));
        Raise(nameof(Error));
        Save.Notify();
    }

    public bool CanClose() => Ready && (!Dirty || discard());

    async Task RunAsync(Func<Task> action, string progress)
    {
        Ready = false;
        Message = progress;
        Error = false;
        Refresh();
        try { await action(); }
        catch (Exception ex)
        {
            Message = ex.Message;
            Error = true;
        }
        finally
        {
            Ready = true;
            Refresh();
        }
    }

    Task SelectAsync(Config file)
    {
        if (!Files.Contains(file) || !CanClose()) return Task.CompletedTask;
        return RunAsync(() => LoadAsync(file), "Читаем настройки…");
    }

    async Task LoadAsync(Config file)
    {
        Current = file;
        editor = null;
        Rows = [];
        Refresh();
        editor = await Task.Run(() => GameConfigEditor.Load(file));
        Rows = editor.Settings.Select(setting => new SettingRow(setting, Edited)).ToArray();
        Message = Rows.Length == 0 ? "В файле нет поддерживаемых параметров." : "";
    }

    async Task SaveAsync()
    {
        if (!Ready || editor == null || !Dirty) return;
        var document = editor;
        await RunAsync(async () =>
        {
            var warning = await Task.Run(() => new Catalog().RunningWarning([document.File]));
            Message = "";
            if (warning.Length > 0 && !confirm(document.File, warning)) return;
            await Task.Run(() => document.Save(SettingsLoader.BackupDirectory));
            Saved = true;
            Message = "Обновляем параметры…";
            await LoadAsync(document.File);
            Message = "Изменения сохранены. Исходный файл доступен в резервных копиях.";
        }, "Сохраняем настройки…");
    }
}
