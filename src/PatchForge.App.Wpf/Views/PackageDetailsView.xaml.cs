using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

public partial class PackageDetailsView : UserControl
{
    public PackageDetailsView(PackageDetailsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
