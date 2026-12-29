using System.Globalization;

namespace CfgBox;

internal sealed record SettingOption(string Value, string Label, bool Recommended = false)
{
    public string Display => $"{Label}  ·  {Value}" + (Recommended ? "  ★" : "");
}

internal sealed class SettingRow(ConfigField setting, Action edited) : ObservableObject
{
    readonly string original = setting.Value;
    public string Label => setting.Label;
    public string? Hint
    {
        get
        {
            if (IsSwitch) return setting.Recommended switch
            {
                "1" => "Рекомендуется — включено",
                "0" => "Рекомендуется — выключено",
                _ => null
            };
            return HasOptions ? RecommendationHint : setting.Hint;
        }
    }
    public string Key => setting.Key;
    public string SwitchState => Enabled ? "Включено" : "Выключено";
    public bool IsSwitch => setting.IsSwitch;
    public SettingOption[] Options { get; } = BuildOptions(setting);
    public string? RecommendationHint => Options.FirstOrDefault(option => option.Recommended) is { } choice
        ? $"Рекомендуется — {choice.Label}" : null;
    public bool HasOptions => Options.Length > 0;

    static SettingOption[] BuildOptions(ConfigField field)
    {
        if (field.Options == null) return [];
        var items = field.Options.OrderBy(pair => pair.Key)
            .Select(pair => new SettingOption(pair.Key.ToString(CultureInfo.InvariantCulture), pair.Value,
                field.MatchesRecommendation(pair.Key.ToString(CultureInfo.InvariantCulture))))
            .ToList();
        if (!items.Any(item => SameNumber(item.Value, field.Value)))
            items.Add(new(field.Value, "Значение из файла"));
        return items.ToArray();
    }

    static bool SameNumber(string a, string b) =>
        a == b || decimal.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var first)
            && decimal.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var second)
            && first == second;

    public SettingOption? SelectedOption
    {
        get => Options.FirstOrDefault(item => SameNumber(item.Value, Value));
        set
        {
            if (value == null || !Options.Contains(value)) return;
            Value = SameNumber(value.Value, original) ? original : value.Value;
        }
    }

    internal string? PresetValue(ConfigPreset preset)
    {
        if (preset.Values.TryGetValue(Key, out var number))
            return setting.Validate(number.ToString(CultureInfo.InvariantCulture));
        return preset.UseRecommended ? setting.Recommended : null;
    }

    internal void Preview(string target)
    {
        if (!SameNumber(Value, target)) Value = target;
    }

    public bool HasRecommendation => setting.Recommended != null;
    public bool Optimize()
    {
        if (setting.Recommended is not { } target || setting.MatchesRecommendation(Value)) return false;
        Value = target;
        return true;
    }

    public bool Changed => original != Value;
    public string OriginalDisplay
    {
        get
        {
            if (IsSwitch && SameNumber(original, "1")) return "Включено";
            if (IsSwitch && SameNumber(original, "0")) return "Выключено";
            var option = Options.FirstOrDefault(item => SameNumber(item.Value, original));
            return option == null ? original : $"{option.Label} · {original}";
        }
    }

    public string Value
    {
        get => setting.Value;
        set
        {
            if (value == setting.Value) return;
            setting.Value = value;
            Raise();
            Raise(nameof(Enabled));
            Raise(nameof(SwitchState));
            Raise(nameof(SelectedOption));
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
    readonly ConfigPreset? preset;
    readonly Func<bool> discard;
    readonly Func<Config, string, bool> confirm;
    readonly ConfigEditorService service;
    ConfigDocument? editor;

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
    public bool CanOptimize => Rows.Any(row => row.HasRecommendation);
    public RelayCommand Optimize { get; }
    public RelayCommand Save { get; }
    public ItemCommand<Config> SelectFile { get; }

    internal ConfigEditorViewModel(string app, List<Config> files,
        Func<bool> discard, Func<Config, string, bool> confirm, ConfigEditorService? service = null, ConfigPreset? preset = null)
    {
        App = app;
        this.preset = preset;
        this.discard = discard;
        this.service = service ?? ConfigEditorService.Default;
        this.confirm = confirm;
        Files = files.Where(f => f.App == app && this.service.Supports(f)).ToArray();
        Optimize = new(ApplyRecommendations, () => Ready && CanOptimize);
        Save = new(SaveAsync, () => Ready && Dirty);
        SelectFile = new(SelectAsync);
        if (Files.Length == 0)
            Message = "Нет файлов для редактирования. Запустите игру, сохраните настройки и обновите список.";
    }

    void ApplyRecommendations()
    {
        int changed = 0;
        foreach (var row in Rows)
            if (row.Optimize()) changed++;
        Error = false;
        Message = changed == 0 ? "Рекомендованные значения уже выставлены."
            : $"Изменено параметров — {changed}. Проверьте подсвеченные строки и нажмите «Сохранить».";
        Raise(nameof(Message));
        Raise(nameof(Error));
    }

    void Refresh()
    {
        Raise(string.Empty);
        Optimize.Notify();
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
        return RunAsync(async () =>
        {
            await LoadAsync(file);
            if (preset != null) PreviewPreset(preset);
        }, "Читаем настройки…");
    }

    void PreviewPreset(ConfigPreset profile)
    {
        var changes = Rows.Select(row => (Row: row, Value: row.PresetValue(profile)))
            .Where(item => item.Value != null).ToList();
        foreach (var item in changes) item.Row.Preview(item.Value!);
        if (changes.Count == 0) Message = "В файле нет параметров этого конфига.";
        else if (!Dirty) Message = "Параметры уже совпадают с выбранным конфигом.";
        else Message = $"«{profile.Name}» · Изменено параметров — {Rows.Count(row => row.Changed)}. Проверьте и сохраните.";
    }

    async Task LoadAsync(Config file)
    {
        Current = file;
        editor = null;
        Rows = [];
        Refresh();
        editor = await Task.Run(() => service.Load(file));
        Rows = editor.Settings.Select(setting => new SettingRow(setting, Edited)).ToArray();
        Message = Rows.Length == 0 ? "В файле нет поддерживаемых параметров." : "";
    }

    async Task SaveAsync()
    {
        if (!Ready || editor == null || !Dirty) return;
        var document = editor;
        await RunAsync(async () =>
        {
            var (readOnly, warning) = await Task.Run(() =>
                (document.IsReadOnly, new Catalog().RunningWarning([document.File])));
            if (readOnly)
            {
                const string request = "Файл доступен только для чтения. Разрешить CfgBox временно снять защиту? " +
                    "После записи атрибут «Только чтение» будет восстановлен.";
                warning = string.IsNullOrEmpty(warning) ? request : request + "\n\n" + warning;
            }
            Message = "";
            if (warning.Length > 0 && !confirm(document.File, warning)) return;
            await Task.Run(() => document.Save(SettingsLoader.BackupDirectory, allowReadOnly: readOnly));
            Saved = true;
            Message = "Обновляем параметры…";
            await LoadAsync(document.File);
            Message = "Изменения сохранены. Исходный файл доступен в резервных копиях.";
        }, "Сохраняем настройки…");
    }
}
