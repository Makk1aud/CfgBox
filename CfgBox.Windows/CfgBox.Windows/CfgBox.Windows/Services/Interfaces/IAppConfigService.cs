namespace CfgBox.Windows.Services.Interfaces;

public interface IAppConfigService
{
    IReadOnlyList<AppConfigManager> Applications { get; }
    Task InitializeAsync(
        CancellationToken cancellationToken = default);
}
