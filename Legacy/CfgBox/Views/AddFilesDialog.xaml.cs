using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CfgBox;

public partial class AddFilesDialog : Window
{
    readonly AddFilesViewModel model;

    public string SelectedApp { get; private set; } = Catalog.CustomApp;
    public bool AddFolder { get; private set; }

    public AddFilesDialog(Window owner, IEnumerable<string> supportedApps, Func<string, double, Border> icon)
    {
        InitializeComponent();
        ((ViewFactory)Resources["AddIconFactory"]).Create = value => value is string name ? icon(name, 24) : null;
        if (owner.IsLoaded) Owner = owner;
        MaxHeight = SystemParameters.WorkArea.Height * .85;
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        Loaded += FocusSearch;
        model = new AddFilesViewModel(supportedApps);
        model.Chosen += (app, folder) =>
        {
            SelectedApp = app;
            AddFolder = folder;
            DialogResult = true;
        };
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.Matches) &&
                Apps.Template?.FindName("Scroll", Apps) is ScrollViewer scroll)
                scroll.ScrollToTop();
        };
        DataContext = model;
    }

    void FocusSearch(object sender, RoutedEventArgs e) => Search.FocusInput();

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (model.Search.Length > 0) model.ClearSearch.Execute(null);
        else Close();
    }
}
