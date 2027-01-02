using System.Windows;
using System.Windows.Controls;

namespace CfgBox.Windows.Views;

public partial class BackupCard : Border
{
    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(nameof(IsExpanded), typeof(bool), typeof(BackupCard));

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public BackupCard() => InitializeComponent();

    private void ToggleDetails(
        object sender,
        RoutedEventArgs e) => IsExpanded = !IsExpanded;
}
