using System.Windows;

namespace CfgBox.Windows.Views;

public partial class ConfigEditorWindow : Window
{
    public ConfigEditorWindow()
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        DataContext = PreviewData.Editor;
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
    }
}
