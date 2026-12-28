using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CfgBox;

public partial class MainWindow : Window
{
    static string BackupDir => SettingsLoader.BackupDirectory;
    readonly List<(CheckBox Box, Config File)> rows = [];
    readonly List<Action> refreshGroups = [];
    readonly ImportStatus imported = new();
    readonly HashSet<string> expandedGroups = [];
    readonly HashSet<string> expandedBackups = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, BitmapSource> installedIcons = [];
    readonly Dictionary<string, TextBlock> activityLabels = [];
    readonly System.Windows.Threading.DispatcherTimer activityTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    List<Config> visibleFiles = [];
    bool checkingActivity;
    Catalog? catalog;
    string? source;
    Button? activeTab;
    bool history;

    public MainWindow()
    {
        InitializeComponent();
        SearchHost.Child = SearchField(appSearch, FilterCards);
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        activityTimer.Tick += async (_, _) => await RefreshActivity();
        Loaded += (_, _) => activityTimer.Start();
        Closed += (_, _) => activityTimer.Stop();
        Loaded += ScanClick;
        Closing += (_, e) => e.Cancel = !Shell.IsEnabled;
    }

    async Task Run(Func<Task> operation)
    {
        if (!Shell.IsEnabled) return;
        Shell.IsEnabled = false;
        Loading.Visibility = Visibility.Visible;
        try { await operation(); }
        catch (Exception ex) { Prompt.Show(this, "Не удалось выполнить операцию", ex.Message); }
        finally
        {
            Shell.IsEnabled = true;
            Loading.Visibility = Visibility.Hidden;
        }
    }

    bool ViewingArchive => !history && source is not null;

    void SecondaryClick(object sender, RoutedEventArgs e)
    {
        if (ViewingArchive) ImportClick(sender, e);
        else ScanOrRefresh();
    }

    void ScanOrRefresh()
    {
        if (history) HistoryClick(this, new());
        else ScanClick(this, new());
    }

    void ResetView(Button active, string title, string hint)
    {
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
        if (active != activeTab) appSearch.Clear();
        activeTab = active;
        history = active == HistoryTab;
        AddFiles.Visibility = active == ExportTab ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = title;
        Hint.Text = hint;
        SecondaryLabel.Text = active == ImportTab ? "Другой архив" : "Обновить";
        SecondaryIcon.Data = (Geometry)FindResource(active == ImportTab ? "Folder" : "Refresh");
        Hint.FontFamily = active == ImportTab ? new FontFamily("Consolas") : FontFamily;
        Footer.Visibility = SelectAll.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        rows.Clear();
        activityLabels.Clear();
        visibleFiles = [];
        refreshGroups.Clear();
        cardApps.Clear();
        Cards.Children.Clear();
        Scroll.ScrollToTop();
    }
}
