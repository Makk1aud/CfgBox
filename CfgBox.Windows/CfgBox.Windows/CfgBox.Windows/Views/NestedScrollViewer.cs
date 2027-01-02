using System.Windows.Controls;
using System.Windows.Input;

namespace CfgBox.Windows.Views;

// Let the enclosing list scroll when the pointer is over a short or exhausted detail list.
public sealed class NestedScrollViewer : ScrollViewer
{
    protected override void OnMouseWheel(
        MouseWheelEventArgs e)
    {
        bool atEdge = e.Delta > 0 ? VerticalOffset <= 0 : VerticalOffset >= ScrollableHeight;
        if (!atEdge) base.OnMouseWheel(e);
    }
}
