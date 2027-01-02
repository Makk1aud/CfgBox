using CfgBox.Windows.Models;
using CfgBox.Windows.Services.Interfaces;

namespace CfgBox.Windows.Services;

public class AppConfigManager(
    string storageKey,
    AppConfigsInfo data,
    IAppConfigStore store)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile AppConfigsInfo _data = data;

    public GeneralInfo GeneralInfo => _data.GeneralInfo;
    public string AppName => GeneralInfo.Name;
    public string Id => GeneralInfo.Id;
    public bool HasSavedConfigs => SavedConfigs.Count > 0;
    public IReadOnlyList<SavedConfig> SavedConfigs => _data.SavedConfigs;
    public SavedConfig? ManualConfig => SavedConfigs.FirstOrDefault(config => config.IsManual);
    public IReadOnlyList<ConfigLocation> Configs => GeneralInfo.Locations;

    public async Task UpdateAppConfigsAsync(
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var updated = await store.LoadAsync(storageKey, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _data = updated;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task AddConfigFolderAsync(
        ConfigLocation folder,
        CancellationToken cancellationToken = default) =>
        ChangeLocationsAsync(() => FindLocation(folder.Root, folder.Directory) is null
            ? [.. Configs, folder]
            : null, cancellationToken);

    public Task AddConfigFileAsync(
        string root,
        string directory,
        ConfigFile file,
        CancellationToken cancellationToken = default) =>
        ChangeLocationsAsync(() =>
        {
            if (Configs.SelectMany(item => item.Files).Any(item => Same(item.Id, file.Id)))
                return null;

            var location = FindLocation(root, directory);
            return location is null
                ? [.. Configs, new ConfigLocation(root, directory, [file])]
                : ReplaceFiles(location, [.. location.Files, file]);
        }, cancellationToken);

    public Task RemoveConfigFileAsync(
        string root,
        string directory,
        string key,
        CancellationToken cancellationToken = default) =>
        ChangeLocationsAsync(() =>
        {
            var location = FindLocation(root, directory);
            if (location is null || !location.Files.Any(file => Same(file.Id, key)))
                return null;

            return ReplaceFiles(location, location.Files.Where(file => !Same(file.Id, key)).ToArray());
        }, cancellationToken);

    private async Task ChangeLocationsAsync(
        Func<IReadOnlyList<ConfigLocation>?> change,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var locations = change();
            if (locations is null)
                return;

            var updated = GeneralInfo with { Locations = locations };
            await store.SaveGeneralInfoAsync(storageKey, updated, cancellationToken).ConfigureAwait(false);
            _data = _data with { GeneralInfo = updated };
        }
        finally
        {
            _gate.Release();
        }
    }

    private ConfigLocation? FindLocation(
        string root,
        string directory) =>
        Configs.FirstOrDefault(item => Same(item.Root, root) && Same(item.Directory, directory));

    private static bool Same(
        string left,
        string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<ConfigLocation> ReplaceFiles(
        ConfigLocation location,
        IReadOnlyList<ConfigFile> files) =>
        Configs.Select(item => item == location ? item with { Files = files } : item).ToArray();
}
