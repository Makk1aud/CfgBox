using System.Windows.Controls;

namespace CfgBox;

public partial class BackupCard : Border
{
    public BackupCard(BackupCardViewModel model, Func<string, double, Border> appIcon)
    {
        InitializeComponent();
        DataContext = model;
        foreach (var name in model.Apps.Take(3))
        {
            var icon = appIcon(name, model.MultipleApps ? 24 : 32);
            icon.Margin = new(0,0,6,0);
            icon.ToolTip = name;
            Icons.Children.Add(icon);
        }
    }
}
