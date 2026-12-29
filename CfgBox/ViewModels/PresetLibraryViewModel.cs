namespace CfgBox;

public sealed record PresetCard(ConfigPreset Preset, string Source, List<Config> Files)
{
    public string TargetLabel => Files.Count switch
    {
        0 => Preset.File.Replace("{number}", "*"),
        1 => System.IO.Path.GetFileName(Files[0].Key),
        _ => $"Файлов на выбор — {Files.Count}"
    };
    public bool Available => Files.Count > 0;
    public string Action => Available ? "Просмотреть" : "Нет файла";
}

public sealed record PresetApplication(string Name, List<PresetCard> Cards)
{
    public bool Found => Cards.Any(card => card.Available);
}

public sealed class PresetLibraryViewModel(IPresetSource bundled, IPresetSource server) : ObservableObject
{
    internal event Action<PresetCard>? PreviewRequested;
    ItemCommand<PresetCard>? preview;
    public ItemCommand<PresetCard> Preview => preview ??= new(card =>
    {
        if (card.Available && Selected?.Cards.Contains(card) == true) PreviewRequested?.Invoke(card);
    });

    public IReadOnlyList<PresetApplication> Apps { get; private set; } = [];
    public string Warning { get; private set; } = "";
    PresetApplication? selected;
    public PresetApplication? Selected
    {
        get => selected;
        set => Set(ref selected, value);
    }

    internal async Task LoadAsync(List<Config> files, CancellationToken cancellation = default)
    {
        var local = await bundled.ListAsync(cancellation);
        IReadOnlyList<ConfigPreset> online = [];
        Warning = "";
        try { online = await server.ListAsync(cancellation); }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            Warning = "Сервер недоступен. Показаны встроенные конфиги.";
        }

        var previous = Selected?.Name;
        var cards = local.Select(p => new PresetCard(p, "Встроенный", p.Targets(files)))
            .Concat(online.Select(p => new PresetCard(p, "Сервер", p.Targets(files))));
        Apps = cards.GroupBy(card => card.Preset.App)
            .Select(group => new PresetApplication(group.Key, group.ToList()))
            .OrderByDescending(app => app.Found).ThenBy(app => app.Name).ToArray();
        Raise(nameof(Apps));
        Selected = Apps.FirstOrDefault(app => app.Name == previous) ?? Apps.FirstOrDefault();
        Raise(nameof(Warning));
    }
}
