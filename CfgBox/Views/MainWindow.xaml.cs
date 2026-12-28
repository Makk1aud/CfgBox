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
            item is ApplicationViewModel app ? AppIcon(app.Name) : null;
        ((ViewFactory)Resources["BackupFactory"]).Create = item =>
            item is BackupCardViewModel backup ? new BackupCard(backup, AppIcon) : null;
        ((ViewFactory)Resources["MenuFactory"]).Create = item =>
            item is FileRowViewModel row ? FileMenu(row) : null;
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

    void ScrollTo(string? app)
    {
        if (FileCards.Items.Count == 0) return;
        var group = model.Files.Groups.FirstOrDefault(g => g.Name == app);
        FileCards.ScrollIntoView(group ?? FileCards.Items[0]);
    }

    void ApplyNavigation()
    {
        var active = model.IsHistory ? HistoryTab : model.IsImport ? ImportTab : ExportTab;
        foreach (var tab in new[] { ExportTab, ImportTab, HistoryTab })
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
        Footer.Visibility = SelectAll.Visibility = model.IsHistory ? Visibility.Collapsed : Visibility.Visible;
    }
}
