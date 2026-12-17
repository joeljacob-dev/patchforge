using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

// Created by the ViewModel DataTemplates in App.xaml; DataContext is the ViewModel.
public partial class RepositoryManagerView : UserControl
{
    public RepositoryManagerView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is RepositoryManagerViewModel viewModel)
                await viewModel.LoadAsync();
        };
    }
}
