using CfgBox.Windows.Models;

namespace CfgBox.Windows.Services.Interfaces;

public interface IAppConfigStore
{
    Task<IReadOnlyDictionary<string, AppConfigsInfo>> LoadAllAsync(
        CancellationToken cancellationToken);
    Task<AppConfigsInfo> LoadAsync(
        string key,
        CancellationToken cancellationToken);
    Task SaveGeneralInfoAsync(
        string key,
        GeneralInfo info,
        CancellationToken cancellationToken);
}
