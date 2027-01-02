using CfgBox.Windows.Services.Interfaces;

namespace CfgBox.Windows.Services;

public sealed class AppConfigService(
    IAppConfigStore store) : IAppConfigService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile IReadOnlyList<AppConfigManager>? _applications;

    public IReadOnlyList<AppConfigManager> Applications => _applications ?? [];

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_applications is not null)
                return;

            var apps = await store.LoadAllAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _applications = apps.Select(app => new AppConfigManager(app.Key, app.Value, store))
                .ToList().AsReadOnly();
        }
        finally
        {
            _gate.Release();
        }
    }
}
