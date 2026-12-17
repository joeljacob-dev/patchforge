using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Packaging;

namespace PatchForge.Tests;

public class ProfileTests
{
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPatchProfileManager _profileManager;

    public ProfileTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"profile_db_{Guid.NewGuid():N}.db");

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _profileManager = new PatchProfileManager(_dbContext);
    }

    [Fact]
    public async Task ListProfiles_BuiltInProfiles_ReturnsFour()
    {
        // Act
        var profiles = await _profileManager.ListProfilesAsync();

        // Assert
        Assert.Equal(4, profiles.Count);
        Assert.Contains(profiles, p => p.Id == "default");
        Assert.Contains(profiles, p => p.Id == "minimal");
        Assert.Contains(profiles, p => p.Id == "visual-customization");
        Assert.Contains(profiles, p => p.Id == "advanced");
    }

    [Fact]
    public async Task CreateProfile_CustomProfile_Success()
    {
        // Act
        var profile = await _profileManager.CreateProfileAsync("My Custom Profile", ProfileType.Custom, "My description");

        // Assert
        Assert.Equal("my-custom-profile", profile.Id);
        Assert.Equal("My Custom Profile", profile.Name);
        Assert.Equal(ProfileType.Custom, profile.Type);
        Assert.Equal("My description", profile.Description);
        Assert.False(profile.IsBuiltIn);
    }

    [Fact]
    public async Task GetProfile_ExistingProfile_ReturnsProfile()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Test Profile", ProfileType.Custom);

        // Act
        var profile = await _profileManager.GetProfileAsync("test-profile");

        // Assert
        Assert.NotNull(profile);
        Assert.Equal("test-profile", profile.Id);
        Assert.Equal("Test Profile", profile.Name);
    }

    [Fact]
    public async Task GetProfile_NonexistentProfile_ReturnsNull()
    {
        // Act
        var profile = await _profileManager.GetProfileAsync("nonexistent");

        // Assert
        Assert.Null(profile);
    }

    [Fact]
    public async Task EnablePackageInProfile_Success()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Enable Test", ProfileType.Custom);

        // Act
        var result = await _profileManager.EnablePackageInProfileAsync("enable-test", "pkg-001");

        // Assert
        Assert.True(result.Success);
        Assert.Contains("pkg-001", result.EnabledPackages);
    }

    [Fact]
    public async Task EnablePackageInProfile_AlreadyEnabled_Warning()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Enable Dup", ProfileType.Custom);
        await _profileManager.EnablePackageInProfileAsync("enable-dup", "pkg-001");

        // Act
        var result = await _profileManager.EnablePackageInProfileAsync("enable-dup", "pkg-001");

        // Assert
        Assert.True(result.Success);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public async Task DisablePackageInProfile_Success()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Disable Test", ProfileType.Custom);
        await _profileManager.EnablePackageInProfileAsync("disable-test", "pkg-001");

        // Act
        var result = await _profileManager.DisablePackageInProfileAsync("disable-test", "pkg-001");

        // Assert
        Assert.True(result.Success);
        Assert.Contains("pkg-001", result.DisabledPackages);
        Assert.DoesNotContain("pkg-001", result.EnabledPackages);
    }

    [Fact]
    public async Task IsPackageEnabledInProfile_Enabled_ReturnsTrue()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("IsEnabled Test", ProfileType.Custom);
        await _profileManager.EnablePackageInProfileAsync("isenabled-test", "pkg-001");

        // Act
        var result = await _profileManager.IsPackageEnabledInProfileAsync("isenabled-test", "pkg-001");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task IsPackageEnabledInProfile_NotEnabled_ReturnsFalse()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("IsNotEnabled Test", ProfileType.Custom);

        // Act
        var result = await _profileManager.IsPackageEnabledInProfileAsync("isnotenabled-test", "pkg-001");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task GetEnabledPackages_WithEnabledPackages_ReturnsList()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("GetEnabled Test", ProfileType.Custom);
        await _profileManager.EnablePackageInProfileAsync("getenabled-test", "pkg-001");
        await _profileManager.EnablePackageInProfileAsync("getenabled-test", "pkg-002");

        // Act
        var packages = await _profileManager.GetEnabledPackagesAsync("getenabled-test");

        // Assert
        Assert.Equal(2, packages.Count);
        Assert.Contains("pkg-001", packages);
        Assert.Contains("pkg-002", packages);
    }

    [Fact]
    public async Task ApplyProfile_Success()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Apply Test", ProfileType.Custom);
        await _profileManager.EnablePackageInProfileAsync("apply-test", "pkg-001");

        // Act
        var result = await _profileManager.ApplyProfileAsync("apply-test");

        // Assert
        Assert.True(result.Success);
        Assert.Single(result.EnabledPackages);
    }

    [Fact]
    public async Task DeleteProfile_BuiltInProfile_Fails()
    {
        // Act
        var result = await _profileManager.DeleteProfileAsync("default");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task DeleteProfile_CustomProfile_Success()
    {
        // Arrange
        await _profileManager.CreateProfileAsync("Delete Custom", ProfileType.Custom);

        // Act
        var result = await _profileManager.DeleteProfileAsync("delete-custom");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task DeleteProfile_NonexistentProfile_Fails()
    {
        // Act
        var result = await _profileManager.DeleteProfileAsync("nonexistent-profile");

        // Assert
        Assert.False(result);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch { }
    }
}
