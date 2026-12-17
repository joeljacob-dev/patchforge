using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

public partial class DashboardView : UserControl
{
    public DashboardView(DashboardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (s, e) => await viewModel.LoadAsync();
    }
}
