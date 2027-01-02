using System.Windows.Data;
using System.Globalization;

namespace CfgBox;

// Bind recycled templates to view-only objects without retaining an old row or command.
public sealed class ViewFactory : IValueConverter
{
    internal Func<object, object?>? Create { get; set; }
    public object? Convert(object value, Type type, object parameter, CultureInfo culture) =>
        value == null ? null : Create?.Invoke(value);

    public object ConvertBack(object value, Type type, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
