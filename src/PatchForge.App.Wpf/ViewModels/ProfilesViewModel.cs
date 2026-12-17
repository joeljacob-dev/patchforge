using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class ProfilesViewModel : ViewModelBase
{
    private readonly IPatchProfileManager _profileManager;

    [ObservableProperty]
    private List<PatchProfile> _profiles = new();

    [ObservableProperty]
    private PatchProfile? _selectedProfile;

    [ObservableProperty]
    private string _newProfileName = string.Empty;

    [ObservableProperty]
    private string _newProfileDescription = string.Empty;

    public ProfilesViewModel(IPatchProfileManager profileManager)
    {
        _profileManager = profileManager;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            Profiles = await _profileManager.ListProfilesAsync();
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
    private async Task CreateProfile()
    {
        if (string.IsNullOrWhiteSpace(NewProfileName)) return;

        ClearError();
        IsLoading = true;

        try
        {
            var profile = await _profileManager.CreateProfileAsync(
                NewProfileName, ProfileType.Custom, NewProfileDescription);
            Profiles.Add(profile);
            NewProfileName = string.Empty;
            NewProfileDescription = string.Empty;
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
    private async Task DeleteProfile()
    {
        if (SelectedProfile == null) return;

        if (!_dialogService.ShowConfirmation(
            $"Are you sure you want to delete profile '{SelectedProfile.Name}'?",
            "Delete Profile"))
        {
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            var result = await _profileManager.DeleteProfileAsync(SelectedProfile.Id);
            if (result)
            {
                Profiles.Remove(SelectedProfile);
                SelectedProfile = null;
            }
            else
            {
                SetError("Cannot delete built-in profile.");
            }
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
    private async Task EnablePackage(string packageId)
    {
        if (SelectedProfile == null) return;

        ClearError();
        var result = await _profileManager.EnablePackageInProfileAsync(SelectedProfile.Id, packageId);
        if (!result.Success)
        {
            SetError(string.Join("; ", result.Errors));
        }
        else
        {
            await LoadAsync();
        }
    }

    [RelayCommand]
    private async Task DisablePackage(string packageId)
    {
        if (SelectedProfile == null) return;

        ClearError();
        var result = await _profileManager.DisablePackageInProfileAsync(SelectedProfile.Id, packageId);
        if (!result.Success)
        {
            SetError(string.Join("; ", result.Errors));
        }
        else
        {
            await LoadAsync();
        }
    }

    private readonly IDialogService _dialogService;

    public ProfilesViewModel(IPatchProfileManager profileManager, IDialogService dialogService)
    {
        _profileManager = profileManager;
        _dialogService = dialogService;
    }

    public bool IsPackageEnabled(string profileId, string packageId)
    {
        var profile = Profiles.FirstOrDefault(p => p.Id == profileId);
        return profile?.EnabledPackageIds.Contains(packageId) == true;
    }
}
