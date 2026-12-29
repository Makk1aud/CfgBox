using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CfgBox;

public partial class ConfigEditorWindow : Window
{
    readonly ConfigEditorViewModel model;
    public bool Saved => model.Saved;

    public ConfigEditorWindow(string app, List<Config> files, ConfigPreset? preset = null)
    {
        InitializeComponent();
        model = new ConfigEditorViewModel(app, files, ConfirmDiscard, ConfirmSave, preset: preset);
        DataContext = model;
        MaxHeight = SystemParameters.WorkArea.Height * .9;
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        Closing += (_, e) => e.Cancel = !model.CanClose();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += async (_, _) =>
        {
            if (model.Files.Length > 0) await model.SelectFile.ExecuteAsync(model.Files[0]);
        };
    }

    bool ConfirmDiscard() => Prompt.Show(this, "Продолжить без сохранения?",
        "Несохранённые изменения будут потеряны.", "ОК");

    bool ConfirmSave(Config file, string warning) => Prompt.Show(this, "Сохранить настройки?",
        file.Label, "Сохранить", warning: warning, paths: [file.Path]);

    void RevealFile(object sender, RoutedEventArgs e)
    {
        if (model.Ready && model.Current is { } file) ExplorerView.Reveal(this, file.Path);
    }

    void CloseEditor(object sender, RoutedEventArgs e) => Close();

    void ChooseFile(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = (Button)sender,
            Placement = PlacementMode.Bottom,
            Style = (Style)Resources["FileMenu"]
        };
        foreach (var file in model.Files)
        {
            menu.Items.Add(new MenuItem
            {
                Header = file.Label,
                ToolTip = file.Path,
                Command = model.SelectFile,
                CommandParameter = file,
                Icon = model.Current == file ? "✓" : null,
                Style = (Style)Resources["FileCommand"]
            });
        }
        menu.IsOpen = menu.HasItems;
    }
}
