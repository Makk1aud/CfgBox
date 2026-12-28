namespace CfgBox;

internal sealed class AddFilesViewModel : ObservableObject
{
    internal sealed record Choice(string Name, RelayCommand Files, RelayCommand Folder)
    {
        public bool IsPersonal => Name == Catalog.CustomApp;
    }

    readonly IReadOnlyList<Choice> apps;
    string search = "";

    public AddFilesViewModel(IEnumerable<string> supportedApps)
    {
        apps = supportedApps.Order().Prepend(Catalog.CustomApp)
            .Select(name => new Choice(name,
                new RelayCommand(() => Chosen?.Invoke(name, false)),
                new RelayCommand(() => Chosen?.Invoke(name, true))))
            .ToArray();
        Matches = apps;
        ClearSearch = new RelayCommand(() => Search = "");
    }

    public string Search
    {
        get => search;
        set
        {
            if (!Set(ref search, value)) return;
            var filter = value.Trim();
            Matches = filter.Length == 0 ? apps : apps.Where(app => Catalog.MatchesSearch(app.Name, filter)).ToArray();
            Raise(nameof(Matches));
        }
    }

    public IReadOnlyList<Choice> Matches { get; private set; }
    public RelayCommand ClearSearch { get; }
    public event Action<string, bool>? Chosen;
}
