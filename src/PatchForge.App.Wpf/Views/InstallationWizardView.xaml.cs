using System.Windows.Controls;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Views;

public partial class InstallationWizardView : UserControl
{
    public InstallationWizardView(InstallationWizardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
