using System.Windows;
using NetworkMonitor.Client.ViewModels;

namespace NetworkMonitor.Client;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}   