using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Services;

public interface INavigationService
{
    object? CurrentView { get; }
    void NavigateTo<TViewModel>() where TViewModel : class;
    void NavigateTo<TViewModel>(object parameter) where TViewModel : class;
    bool CanGoBack { get; }
    void GoBack();
}

public class NavigationService : INavigationService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly Stack<object> _history = new();
    private object? _currentView;

    public NavigationService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public object? CurrentView => _currentView;

    public bool CanGoBack => _history.Count > 0;

    public void NavigateTo<TViewModel>() where TViewModel : class
    {
        if (_currentView != null)
        {
            _history.Push(_currentView);
        }

        _currentView = _serviceProvider.GetRequiredService<TViewModel>();
    }

    public void NavigateTo<TViewModel>(object parameter) where TViewModel : class
    {
        if (_currentView != null)
        {
            _history.Push(_currentView);
        }

        _currentView = _serviceProvider.GetRequiredService<TViewModel>();

        if (_currentView is INavigationAware navigationAware)
        {
            navigationAware.OnNavigatedTo(parameter);
        }
    }

    public void GoBack()
    {
        if (_history.Count > 0)
        {
            _currentView = _history.Pop();
        }
    }
}

public interface INavigationAware
{
    void OnNavigatedTo(object? parameter);
}
