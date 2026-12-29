using System.IO;

namespace CfgBox;

public sealed partial class Catalog
{
    readonly Dictionary<string, AppDefinition> apps;
    internal IEnumerable<string> SupportedApps => apps.Keys;
    readonly ProcessActivity activity;
    readonly BuiltInDiscovery builtIn;
    readonly CustomFileIndex index;

    public Catalog() : this(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolderOption.DoNotVerify), SteamLocator.FindSteam(),
        local: UserFolder(Environment.SpecialFolder.LocalApplicationData),
        documents: UserFolder(Environment.SpecialFolder.MyDocuments),
        profile: UserFolder(Environment.SpecialFolder.UserProfile),
        desktop: UserFolder(Environment.SpecialFolder.DesktopDirectory),
        savedGames: SavedGamesFolder.Current()) { }

    static string UserFolder(Environment.SpecialFolder folder) =>
        Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    public Catalog(string roaming, string steam, Func<string, bool>? isRunning = null, string? definitionsDirectory = null,
        string? local = null, string? documents = null, string? profile = null, string? desktop = null,
        string? savedGames = null)
    {
        apps = SettingsLoader.LoadApps(definitionsDirectory);
        roaming = Path.GetFullPath(roaming);
        steam = Path.GetFullPath(steam);
        var roots = new Dictionary<string, string>
        {
            ["SavedGames"] = savedGames ?? Path.Combine(profile ?? Path.GetFullPath("..", roaming), "Saved Games"),
            ["Roaming"] = roaming,
            ["Steam"] = steam,
            ["Local"] = local ?? Path.GetFullPath("../Local", roaming),
            ["Documents"] = documents ?? Path.GetFullPath("../Documents", roaming)
        };
        activity = new ProcessActivity(apps, isRunning);
        var libraries = SteamLocator.SteamLibraries(steam).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        builtIn = new BuiltInDiscovery(apps.Values, roots, libraries);
        index = new CustomFileIndex(roots["Local"]);
        custom = new CustomPaths(roots, profile, desktop, index, libraries);
    }

    public string? ScanWarning => index.Warning;

    public List<Config> Scan() => builtIn.Scan().Concat(custom.Scan())
        .DistinctBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
        .OrderBy(file => file.App).ThenBy(file => file.Label).ToList();

    public Config? Resolve(string app, string key) =>
        CustomKey.IsCustom(app, key) ? custom.Preview(app, key) : builtIn.Resolve(app, key);

    internal List<Config> DeletionFiles(IReadOnlyList<Config> files) => builtIn.DeletionFiles(files);
    public string ActivityLabel(string app) => activity.ActivityLabel(app);
    public string RunningWarning(IEnumerable<Config> files) => activity.RunningWarning(files);
    internal static string? FindSteamFile(string relative) => SteamLocator.FindSteamFile(relative);
    internal static bool SafeRelative(string value) => DiscoveryPaths.SafeRelative(value);
    static bool Unavailable(Exception error) => DiscoveryPaths.Unavailable(error);

    public const string CustomApp = "Мои файлы";
    readonly CustomPaths custom;

    public void AddCustomFiles(IEnumerable<string> paths, string app = CustomApp) =>
        custom.Add(paths, SupportedOwner(app));

    public void AddCustomFolder(string path, string app = CustomApp) =>
        custom.AddFolder(path, SupportedOwner(app));

    string SupportedOwner(string app)
    {
        if (app == CustomApp) return app;
        if (apps.TryGetValue(app, out var definition)) return definition.Name;
        throw new InvalidDataException("Выберите приложение из каталога.");
    }

    public void ForgetCustomFolder(string key) => custom.ForgetFolder(key);
    public Config RefreshDestination(Config file) => custom.Refresh(file);
    public void RememberImports(IEnumerable<Config> files) => custom.Remember(files);
    public void ForgetCustomFile(string key) => custom.Forget(key);
    public Config ChooseFolder(Config file, string folder)
    {
        previousApproval = null;
        return custom.Choose(file, folder);
    }

    // Compatibility for Archive.Import callers that confirm paths before starting an import.
    ImportApproval? previousApproval;

    public void ApproveCustomFiles(IEnumerable<Config> files)
    {
        previousApproval = null;
        previousApproval = ConfirmImport(files.Where(file => file.IsCustom));
    }

    internal ImportApproval? TakeApproval() => Interlocked.Exchange(ref previousApproval, null);

    internal Config ForBackup(Config file) =>
        file.IsCustom ? file with { Key = CustomKey.File(file.App, custom.KeyFor(file.Path)) } : file;

    public ImportApproval ConfirmImport(IEnumerable<Config> files) => new(files, builtIn, custom);
}
