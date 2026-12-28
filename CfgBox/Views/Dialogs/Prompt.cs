using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace CfgBox;

public static class Prompt
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void DarkTitleBar(Window window)
    {
        const int useImmersiveDarkMode = 20;
        int enabled = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, useImmersiveDarkMode, ref enabled, sizeof(int));
    }

    public static bool Show(Window owner, string title, string message, string? action = null,
        bool destructive = false, string? warning = null, IEnumerable<string>? paths = null)
        => Create(owner, title, message, action, destructive, warning, paths).ShowDialog() == true;

    public static Window Create(Window owner, string title, string message, string? action = null,
        bool destructive = false, string? warning = null, IEnumerable<string>? paths = null)
    {
        var theme = new ResourceDictionary
        {
            Source = new Uri("/CfgBox;component/Styles/Theme.xaml", UriKind.Relative)
        };
        Brush Color(string key) => (Brush)theme[key];
        var work = SystemParameters.WorkArea;
        var dialog = new Window
        {
            Title = "CfgBox",
            Resources = theme,
            Background = Color("Canvas"),
            Foreground = Color("Ink"),
            FontFamily = (FontFamily)theme["BodyFont"],
            FontSize = 14,
            Width = Math.Min(524, work.Width * .94),
            MaxHeight = Math.Min(638, work.Height * .9),
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            UseLayoutRounding = true
        };
        if (new WindowInteropHelper(owner).Handle != IntPtr.Zero) dialog.Owner = owner;
        dialog.SourceInitialized += (_, _) => DarkTitleBar(dialog);

        var layout = new DockPanel();
        dialog.Content = layout;
        var footer = new Border
        {
            Background = Color("Panel"),
            BorderBrush = Color("Hairline"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 16, 24, 16)
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        footer.Child = buttons;
        var close = new Button
        {
            Content = action is null ? "Закрыть" : "Отмена",
            IsDefault = true,
            IsCancel = true,
            MinWidth = 94
        };
        buttons.Children.Add(close);
        FocusManager.SetFocusedElement(dialog, close);
        if (action is not null)
        {
            close.Style = (Style)theme["OutlineButton"];
            var accept = new Button { Content = action, Margin = new Thickness(10, 0, 0, 0) };
            if (destructive)
            {
                accept.Background = Color("Danger");
                accept.Foreground = Color("OnPrimary");
                accept.BorderBrush = Color("Danger");
            }
            accept.Click += (_, _) => dialog.DialogResult = true;
            buttons.Children.Add(accept);
        }

        var body = new StackPanel { Margin = new Thickness(24, 22, 24, 24) };
        layout.Children.Add(new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = body
        });
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = (FontFamily)theme["DisplayFont"],
            FontWeight = FontWeights.SemiBold,
            FontSize = 21,
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(new TextBlock
        {
            Text = message,
            Margin = new Thickness(0, 10, 0, 0),
            Foreground = Color("Muted"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 21
        });
        if (!string.IsNullOrWhiteSpace(warning))
        {
            var accent = Color(destructive ? "Danger" : "Warning");
            body.Children.Add(new Border
            {
                Margin = new Thickness(0, 16, 0, 0),
                Padding = new Thickness(12, 10, 12, 10),
                Background = Color("Raised"),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(3, 0, 0, 0),
                BorderBrush = accent,
                Child = new TextBlock
                {
                    Text = warning.Trim(), Foreground = accent, TextWrapping = TextWrapping.Wrap, LineHeight = 20
                }
            });
        }
        if (paths is not null)
        {
            var list = new StackPanel();
            foreach (var path in paths)
            {
                list.Children.Add(new Border
                {
                    BorderBrush = Color("Hairline"),
                    BorderThickness = new Thickness(0, list.Children.Count == 0 ? 0 : 1, 0, 0),
                    Padding = new Thickness(12, 9, 12, 9),
                    Child = new TextBlock
                    {
                        Text = path, FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 19
                    }
                });
            }
            if (list.Children.Count > 0)
                body.Children.Add(new Border
                {
                    Background = Color("Panel"),
                    BorderBrush = Color("Hairline"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(0, 16, 0, 0),
                    Child = list
                });
        }
        return dialog;
    }
}
