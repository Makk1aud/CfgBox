using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CfgBox;

public partial class MainWindow
{
    async Task LoadIcons(IEnumerable<string> names, bool reset)
    {
        if (reset) installedIcons.Clear();
        var missing = names.Distinct()
            .Where(name => !installedIcons.ContainsKey(name)).ToArray();
        if (missing.Length == 0) return;
        var icons = await Task.Run(() => missing.Where(InstalledIcons.Supports)
            .ToDictionary(name => name, InstalledIcons.Load));
        foreach (var (name, icon) in icons)
            if (icon != null) installedIcons[name] = icon;
    }

    static BitmapSource GrayIcon(BitmapSource source)
    {
        var image = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            var gray = (byte)((pixels[i] * 11 + pixels[i + 1] * 59 + pixels[i + 2] * 30) / 100);
            pixels[i] = pixels[i + 1] = pixels[i + 2] = gray;
        }
        return BitmapSource.Create(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
    }

    Border AppIcon(string name, double size = 36) => AppIcon(name, size, false);

    Border AppIcon(string name, double size, bool muted)
    {
        if (installedIcons.TryGetValue(name, out var bitmap))
        {
            var image = new Image { Source = muted ? GrayIcon(bitmap) : bitmap, Opacity = muted ? .64 : 1, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return new Border { Width = size, Height = size, Margin = new(8,0,10,0), Child = image };
        }
        return FallbackIcon(name, size, muted);
    }

    Border FallbackIcon(string name, double size, bool muted = false)
    {
        // An imported archive may refer to software that isn't installed yet.
        const string generic = "M2 3 H22 V21 H2 Z M6 9 H18 M6 15 H12";
        var shape = name switch
        {
            "Apex Legends" => "M12 2 L23 22 16 19 12 11 8 19 1 22 Z",
            "Counter-Strike 2" => "M12 3 A9 9 0 1 1 11.99 3 M12 0 V7 M12 17 V24 M0 12 H7 M17 12 H24 M11 12 H13",
            "Visual Studio Code" => "M7 6 L1 12 7 18 M17 6 L23 12 17 18 M14 3 L10 21",
            "OBS Studio" => "M4 5 H14 Q16 5 16 7 V17 Q16 19 14 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M16 10 L22 6 V18 L16 14 M6 9 H8",
            "Minecraft" => "M12 1 L22 6.5 22 17.5 12 23 2 17.5 2 6.5 Z M2 6.5 L12 12 22 6.5 M12 12 V23 M7 4 L17 9.25 M17 4 L7 9.25",
            _ => generic
        };
        var tint = muted ? Colors.Gray : name switch
        {
            "Apex Legends" => Color.FromRgb(255,97,94),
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
            Child = muted && shape == generic ? new TextBlock
            {
                Text = name[..1].ToUpperInvariant(), FontWeight = FontWeights.Bold, Foreground = Paint("Muted"),
                FontSize = 17, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            } : new System.Windows.Shapes.Path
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
