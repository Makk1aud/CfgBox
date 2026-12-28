using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
    Brush Paint(string token) => (Brush)FindResource(token);
    static string Plural(int n, string one, string few, string many) => (n % 100) is 11 or 12 or 13 or 14
        ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };

    static string Size(long bytes) => bytes switch
    {
        >= 1073741824 => $"{bytes / 1073741824d:0.##} ГБ",
        >= 1048576 => $"{bytes / 1048576d:0.#} МБ",
        >= 1024 => $"{bytes / 1024d:0.#} КБ",
        _ => $"{bytes} Б"
    };

    TextBlock Text(string text, string color = "Muted", double size = 14) => new()
    {
        Text = text, Foreground = Paint(color), FontSize = size, VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    void Empty(string text)
    {
        var info = Text(text, "Muted", 15);
        info.TextWrapping = TextWrapping.Wrap;
        info.Margin = new Thickness(15, 32, 15, 12);
        Cards.Children.Add(info);
    }

    static void Dock(Panel panel, UIElement child, Dock side)
    {
        DockPanel.SetDock(child, side);
        panel.Children.Add(child);
    }

    System.Windows.Shapes.Path FolderIcon() => new()
    {
        Data = Geometry.Parse("M2,16 V4 Q2,2 4,2 H9 L11.5,4.5 H18 Q20,4.5 20,6.5 V8 " +
                              "M2,16 Q2,18 4,18 H18 Q19.5,18 20,16.5 L23,9.5 Q23.5,8 22,8 H7 Q5.5,8 5,9.5 L2,16"),
        Stroke = Paint("Primary"), StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Stretch = Stretch.Uniform, Width = 21, Height = 17
    };

    MenuItem DeleteCommand(string caption) => new()
    {
        Header = caption, Style = (Style)FindResource("FileCommand"), Foreground = Paint("Danger"),
        Icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M2,5 H18 M7,5 V2 H13 V5 M4,5 L5,18 H15 L16,5 M8,8 V15 M12,8 V15"),
            Stroke = Paint("Danger"), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round,
            Width = 21, Height = 20
        }
    };
}
