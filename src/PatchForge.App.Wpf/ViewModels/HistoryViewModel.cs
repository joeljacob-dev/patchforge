using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class HistoryViewModel : ViewModelBase
{
    private readonly IPatchHistoryStore _historyStore;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private List<PatchHistoryEntry> _history = new();

    [ObservableProperty]
    private PatchHistoryEntry? _selectedEntry;

    public HistoryViewModel(IPatchHistoryStore historyStore, IDialogService dialogService)
    {
        _historyStore = historyStore;
        _dialogService = dialogService;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            History = await _historyStore.GetAllHistoryAsync(100);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RollbackEntry()
    {
        if (SelectedEntry == null || !SelectedEntry.Success) return;

        if (!_dialogService.ShowConfirmation(
            $"Are you sure you want to rollback '{SelectedEntry.PatchName}'?",
            "Rollback"))
        {
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            var result = await _historyStore.GetHistoryForPatchAsync(SelectedEntry.PatchId);
            _dialogService.ShowMessage(
                $"Rollback would restore {result.Count} file(s) for patch '{SelectedEntry.PatchName}'.",
                "Rollback");
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }
}
