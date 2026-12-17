using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

// Created by the ViewModel DataTemplates in App.xaml; DataContext is the ViewModel.
public partial class HistoryView : UserControl
{
    public HistoryView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is HistoryViewModel viewModel)
                await viewModel.LoadAsync();
        };
    }
}
