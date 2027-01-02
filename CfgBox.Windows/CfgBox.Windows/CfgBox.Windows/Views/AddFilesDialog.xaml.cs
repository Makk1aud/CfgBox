using System.Windows;
using System.Windows.Input;

namespace CfgBox.Windows.Views;

public partial class AddFilesDialog : Window
{
    public AddFilesDialog()
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.85;
        Apps.ItemsSource = PreviewData.Destinations;
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        Loaded += (_, _) => Search.FocusInput();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };
    }
}
