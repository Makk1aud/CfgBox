using System.Windows;
using CfgBox.Windows.ViewModels;

namespace CfgBox.Windows.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
