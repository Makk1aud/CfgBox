using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CfgBox.Windows.Views;

public partial class SearchBox : UserControl
{
    public static readonly DependencyProperty QueryProperty = DependencyProperty.Register(
        nameof(Query), typeof(string), typeof(SearchBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public string Query
    {
        get => (string)GetValue(QueryProperty);
        set => SetValue(QueryProperty, value);
    }

    public SearchBox() => InitializeComponent();

    public void FocusInput() => Input.Focus();

    void Clear(
        object sender,
        RoutedEventArgs e)
    {
        Input.Clear();
        FocusInput();
    }

    void KeyPressed(
        object sender,
        KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Input.Text.Length == 0) return;
        e.Handled = true;
        Input.Clear();
    }
}
