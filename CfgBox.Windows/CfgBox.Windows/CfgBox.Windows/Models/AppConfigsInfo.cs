namespace CfgBox.Windows.Models;

public sealed record AppConfigsInfo(
    GeneralInfo GeneralInfo,
    IReadOnlyList<SavedConfig> SavedConfigs);
