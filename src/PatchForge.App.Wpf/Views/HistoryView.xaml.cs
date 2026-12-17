using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

public partial class HistoryView : UserControl
{
    public HistoryView(HistoryViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (s, e) => await viewModel.LoadAsync();
    }
}
