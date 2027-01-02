using CommunityToolkit.Mvvm.ComponentModel;

namespace CfgBox.Windows.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "CfgBox";
}
