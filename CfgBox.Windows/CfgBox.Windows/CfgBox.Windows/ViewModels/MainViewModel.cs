using CfgBox.Windows.Services;
using CfgBox.Windows.Services.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CfgBox.Windows.ViewModels;

public sealed partial class MainViewModel(
    IAppConfigService service) : ObservableObject
{
    public IReadOnlyList<AppConfigManager> Applications => service.Applications;

    [ObservableProperty]
    public partial string Title { get; set; } = "CfgBox";
}
