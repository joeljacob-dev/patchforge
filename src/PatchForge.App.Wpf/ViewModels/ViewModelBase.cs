using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PatchForge.App.Wpf.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    private bool _isLoading;
    private string? _statusMessage;
    private string? _errorMessage;
    private bool _hasError;

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public bool HasError
    {
        get => _hasError;
        set => SetProperty(ref _hasError, value);
    }

    protected void SetError(string? message)
    {
        ErrorMessage = message;
        HasError = !string.IsNullOrEmpty(message);
    }

    protected void ClearError()
    {
        ErrorMessage = null;
        HasError = false;
    }

    protected async Task ExecuteAsync(Func<Task> action, string? statusMessage = null)
    {
        ClearError();
        IsLoading = true;
        StatusMessage = statusMessage;

        try
        {
            await action();
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }
}
