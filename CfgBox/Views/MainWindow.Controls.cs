using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
    Brush Paint(string token) => (Brush)FindResource(token);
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
