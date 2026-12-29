using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CfgBox;

public partial class MainWindow : Window
{
    readonly Dictionary<string, BitmapSource> installedIcons = [];
    readonly DispatcherTimer activityTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly MainViewModel model;

    public MainWindow()
    {
        InitializeComponent();
        model = new(this, () => new Catalog(), LoadIcons);
        ((ViewFactory)Resources["AppIconFactory"]).Create = item =>
            item switch
            {
                ApplicationViewModel app => AppIcon(app.Name),
                PresetApplication preset => AppIcon(preset.Name, 28, !preset.Found),
                DirectoryEntry row => AppIcon(row.Name, 36, muted: !row.Found),
                _ => null
            };
        ((ViewFactory)Resources["BackupFactory"]).Create = item =>
            item is BackupCardViewModel backup ? new BackupCard(backup, AppIcon) : null;
        ((ViewFactory)Resources["MenuFactory"]).Create = item =>
            item switch
            {
                FileRowViewModel row => FileMenu(row),
                ApplicationViewModel app => GroupMenu(app),
                DirectoryEntry entry when !entry.Editor && model.HasEditor(entry.Name) => MissingAppMenu(entry.Name),
                DirectoryEntry entry when entry.Found => ApplicationMenu(entry.Files, new MenuItem
                {
                    Header = "Настроить", Command = model.OpenEntry, CommandParameter = entry
                }),
                _ => null
            };

        model.Library.PreviewRequested += card =>
        {
            var dialog = new ConfigEditorWindow(card.Preset.App, card.Files, card.Preset) { Owner = this };
            dialog.ShowDialog();
        };
        DataContext = model;
        model.ScrollRequested += ScrollTo;
        model.PropertyChanged += (_, args) =>
        {
            if (string.IsNullOrEmpty(args.PropertyName)) ApplyNavigation();
        };
        ApplyNavigation();
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        activityTimer.Tick += async (_, _) =>
        {
            if (WindowState != WindowState.Minimized) await model.RefreshActivity();
        };
        Loaded += (_, _) => { activityTimer.Start(); model.Scan.Execute(null); };
        Closed += (_, _) => activityTimer.Stop();
        Closing += (_, e) => e.Cancel = model.IsBusy;
    }

    bool IUserInteraction.EditConfig(string app, List<Config> files)
    {
        var dialog = new ConfigEditorWindow(app, files) { Owner = this };
        dialog.ShowDialog();
        return dialog.Saved;
    }

    void ScrollTo(string? app)
    {
        if (FileCards.Items.Count == 0) return;
        var group = model.Files.Groups.FirstOrDefault(g => g.Name == app);
        FileCards.ScrollIntoView(group ?? FileCards.Items[0]);
    }

    void ApplyNavigation()
    {
        var active = model.Current switch
        {
            Page.Presets => PresetsTab,
            Page.Management => ManagementTab,
            Page.History => HistoryTab,
            Page.Import => ImportTab,
            _ => ExportTab
        };
        foreach (var tab in new[] { ExportTab, ImportTab, ManagementTab, PresetsTab, HistoryTab })
        {
            if (tab == active)
            {
                tab.Background = Paint("Selected");
                tab.Foreground = Paint("Primary");
            }
            else
            {
                tab.ClearValue(BackgroundProperty);
                tab.ClearValue(ForegroundProperty);
            }
        }
        SecondaryIcon.Data = (System.Windows.Media.Geometry)FindResource(model.IsImport ? "Folder" : "Refresh");
        ActionIcon.Data = (System.Windows.Media.Geometry)FindResource(model.IsImport ? "Download" : "Upload");
        Hint.FontFamily = model.IsImport ? new System.Windows.Media.FontFamily("Consolas") : FontFamily;
        var listVisibility = model.IsPresets ? Visibility.Collapsed : Visibility.Visible;
        SearchHost.Visibility = ListToolbar.Visibility = FileCards.Visibility = NoMatches.Visibility = listVisibility;
        Footer.Visibility = SelectAll.Visibility = model.IsExport || model.IsImport ? Visibility.Visible : Visibility.Collapsed;
    }
}
