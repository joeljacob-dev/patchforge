using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class HistoryViewModel : ViewModelBase
{
    private readonly IPatchHistoryStore _historyStore;
    private readonly IPackageInstaller _installer;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private List<PatchHistoryEntry> _history = new();

    [ObservableProperty]
    private PatchHistoryEntry? _selectedEntry;

    public HistoryViewModel(IPatchHistoryStore historyStore, IPackageInstaller installer, IDialogService dialogService)
    {
        _historyStore = historyStore;
        _installer = installer;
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
        // Failed installs are included: if their automatic undo failed, this retries it.
        if (SelectedEntry is not { Operation: PatchOperationType.Apply } entry) return;

        if (!_dialogService.ShowConfirmation(
            $"Roll back '{entry.PatchName}'? Every file it changed in {entry.TargetAppName} will be restored.",
            "Rollback"))
        {
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            var result = await _installer.RollbackInstallationAsync(entry.PatchId);
            if (result.Success)
                _dialogService.ShowMessage(
                    $"'{entry.PatchName}' was rolled back. {result.AppliedFiles.Length} file(s) restored.", "Rollback");
            else
                SetError($"Rollback failed: {result.ErrorMessage}");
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
}
