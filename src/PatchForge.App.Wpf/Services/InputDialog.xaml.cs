using System.Windows;

namespace PatchForge.App.Wpf.Services;

public partial class InputDialog : Window
{
    public string Message { get; }
    public string Title { get; }
    public string InputValue { get; set; } = string.Empty;

    public InputDialog(string message, string title, string? defaultValue = null)
    {
        Message = message;
        Title = title;
        InputValue = defaultValue ?? string.Empty;
        InitializeComponent();
        DataContext = this;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
