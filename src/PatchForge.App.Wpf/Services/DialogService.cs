using System.Windows;

namespace PatchForge.App.Wpf.Services;

public interface IDialogService
{
    bool ShowMessage(string message, string title, MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None);
    bool ShowConfirmation(string message, string title);
    string? ShowInput(string message, string title, string? defaultValue = null);
}

public class DialogService : IDialogService
{
    public bool ShowMessage(string message, string title, MessageBoxButton button = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None)
    {
        var result = MessageBox.Show(message, title, button, icon);
        return result == MessageBoxResult.OK || result == MessageBoxResult.Yes;
    }

    public bool ShowConfirmation(string message, string title)
    {
        var result = MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
        return result == MessageBoxResult.Yes;
    }

    public string? ShowInput(string message, string title, string? defaultValue = null)
    {
        var dialog = new InputDialog(message, title, defaultValue);
        var result = dialog.ShowDialog();
        return result == true ? dialog.InputValue : null;
    }
}
