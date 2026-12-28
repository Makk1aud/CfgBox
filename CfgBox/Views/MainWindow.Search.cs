using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
    readonly TextBox appSearch = new();
    readonly Dictionary<Border, string[]> cardApps = [];
    string unfilteredCount = "";
    string query = "";

    static bool MatchesApp(string name, string filter) =>
        filter.Length == 0 || Catalog.MatchesSearch(name, filter);

    Border SearchField(TextBox input, Action<string> changed)
    {
        const string hint = "Поиск по названию приложения";
        var frame = new Border
        {
            Background = Paint("Panel"), BorderBrush = Paint("Hairline"), BorderThickness = new(1),
            CornerRadius = new(8), Height = 38, Padding = new(12,0,4,0)
        };
        var layout = new DockPanel();
        frame.Child = layout;
        var glass = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M13 7 A6 6 0 1 1 1 7 A6 6 0 1 1 13 7 M11 11 L16 16"),
            Stroke = Paint("Muted"), StrokeThickness = 1.6, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center, Margin = new(0,0,9,0)
        };
        Dock(layout, glass, System.Windows.Controls.Dock.Left);
        var clear = new Button
        {
            Content = "×", FontSize = 19, Width = 32, Height = 32, Padding = new(0),
            Style = (Style)FindResource("LinkButton"), ToolTip = "Очистить поиск",
            Visibility = Visibility.Collapsed
        };
        System.Windows.Automation.AutomationProperties.SetName(clear, "Очистить поиск");
        Dock(layout, clear, System.Windows.Controls.Dock.Right);
        var field = new Grid();
        var placeholder = Text(hint, "Muted", 13);
        placeholder.IsHitTestVisible = false;
        placeholder.Margin = new(2,0,0,0);
        input.Foreground = Paint("Ink");
        input.Background = Brushes.Transparent;
        input.BorderThickness = new(0);
        input.CaretBrush = Paint("Primary");
        input.VerticalContentAlignment = VerticalAlignment.Center;
        input.FontSize = 14;
        input.Padding = new(0);
        input.FocusVisualStyle = null;
        System.Windows.Automation.AutomationProperties.SetName(input, hint);
        field.Children.Add(input);
        field.Children.Add(placeholder);
        layout.Children.Add(field);
        input.GotKeyboardFocus += (_, _) => frame.BorderBrush = Paint("Primary");
        input.LostKeyboardFocus += (_, _) => frame.BorderBrush = Paint("Hairline");
        input.TextChanged += (_, _) =>
        {
            bool empty = input.Text.Length == 0;
            placeholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            changed(input.Text.Trim());
        };
        clear.Click += (_, _) => { input.Clear(); input.Focus(); };
        input.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape || input.Text.Length == 0) return;
            input.Clear();
            args.Handled = true;
        };
        return frame;
    }

    void FinishCards()
    {
        unfilteredCount = Count.Text;
        FilterCards(appSearch.Text.Trim());
    }

    void FilterCards(string filter)
    {
        query = filter;
        int shown = 0;
        foreach (var (card, apps) in cardApps)
        {
            bool match = query.Length == 0 || apps.Any(app => MatchesApp(app, query));
            card.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match) shown++;
        }
        bool noMatch = shown == 0 && cardApps.Count != 0;
        NoMatches.Visibility = noMatch ? Visibility.Visible : Visibility.Collapsed;
        NoMatches.Text = history ? "Копий с этим приложением нет" : "Приложения не найдены";
        Count.Text = query.Length == 0 ? unfilteredCount : $"Найдено {shown} из {cardApps.Count}";
        if (!history) UpdateSelection();
        Scroll.ScrollToTop();
    }

    List<CheckBox> MatchingBoxes() =>
        rows.Where(row => MatchesApp(row.File.App, query)).Select(row => row.Box).ToList();
}
