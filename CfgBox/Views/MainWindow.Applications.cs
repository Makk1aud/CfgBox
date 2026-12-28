using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
    void SetActivity(TextBlock label, string status)
    {
        label.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        label.Text = "●  " + status;
        label.Foreground = Paint(status == "Запущено" ? "Primary" : "Warning");
    }

    [MemberNotNullWhen(true, nameof(catalog))]
    bool CanRefreshActivity =>
        catalog is not null && activityLabels.Count > 0 &&
        !checkingActivity && Shell.IsEnabled && WindowState != WindowState.Minimized;

    async Task RefreshActivity()
    {
        if (!CanRefreshActivity) return;
        checkingActivity = true;
        try
        {
            var local = catalog;
            var apps = activityLabels.Keys.ToArray();
            var states = await Task.Run(() => apps.ToDictionary(app => app, local.ActivityLabel));
            if (catalog != local) return;
            foreach (var (app, status) in states)
                if (activityLabels.TryGetValue(app, out var label) && label.Text != "●  " + status)
                    SetActivity(label, status);
        }
        finally { checkingActivity = false; }
    }

    async Task LoadIcons(IEnumerable<Config> files)
    {
        var missing = files.Select(f => f.App).Distinct()
            .Where(name => InstalledIcons.Supports(name))
            .Where(name => !installedIcons.ContainsKey(name)).ToArray();
        if (missing.Length == 0) return;
        var icons = await Task.Run(() => missing.ToDictionary(name => name, InstalledIcons.Load));
        foreach (var (name, icon) in icons)
            if (icon != null) installedIcons[name] = icon;
    }

    Border AppIcon(string name, double size = 36)
    {
        if (installedIcons.TryGetValue(name, out var bitmap))
        {
            var image = new Image { Source = bitmap, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return new Border { Width = size, Height = size, Margin = new(8,0,10,0), Child = image };
        }
        return FallbackIcon(name, size);
    }

    Border FallbackIcon(string name, double size)
    {
        // An imported archive may refer to software that isn't installed yet.
        var shape = name switch
        {
            "Counter-Strike 2" => "M12 3 A9 9 0 1 1 11.99 3 M12 0 V7 M12 17 V24 M0 12 H7 M17 12 H24 M11 12 H13",
            "Visual Studio Code" => "M7 6 L1 12 7 18 M17 6 L23 12 17 18 M14 3 L10 21",
            "OBS Studio" => "M4 5 H14 Q16 5 16 7 V17 Q16 19 14 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M16 10 L22 6 V18 L16 14 M6 9 H8",
            "Minecraft" => "M12 1 L22 6.5 22 17.5 12 23 2 17.5 2 6.5 Z M2 6.5 L12 12 22 6.5 M12 12 V23 M7 4 L17 9.25 M17 4 L7 9.25",
            _ => "M2 3 H22 V21 H2 Z M6 9 H18 M6 15 H12"
        };
        var tint = name switch
        {
            "Counter-Strike 2" => Color.FromRgb(249,171,73),
            "Visual Studio Code" => Color.FromRgb(88,171,255),
            "OBS Studio" => Color.FromRgb(173,147,250),
            "Minecraft" => Color.FromRgb(98,207,136),
            _ => Colors.Silver
        };
        return new Border
        {
            Width = size, Height = size, CornerRadius = new(size / 4),
            Background = new SolidColorBrush(tint) { Opacity = .13 },
            Margin = new(8,0,10,0),
            Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(shape), Width = size * .62, Height = size * .62,
                Stroke = new SolidColorBrush(tint), StrokeThickness = 1.7, Stretch = Stretch.Uniform,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };
    }
}
