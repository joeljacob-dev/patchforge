using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

// Created by the ViewModel DataTemplates in App.xaml; DataContext is the ViewModel.
public partial class RepositoryView : UserControl
{
    public RepositoryView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is RepositoryViewModel viewModel)
                await viewModel.LoadAsync();
        };
    }
}
