using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

/// <summary>
/// End-to-end install and rollback against real files on disk.
/// </summary>
public sealed class InstallerApplyRollbackTests : IDisposable
{
    private const string AppId = "test-app";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pf_installer_{Guid.NewGuid():N}");
    private readonly string _appDir;
    private readonly string _buildDir;
    private readonly PatchForgeDbContext _db;
    private readonly PackageSigningService _signing = new();
    private readonly PackageTrustService _trust;
    private readonly LocalPatchRepository _repo;
    private readonly BackupManager _backups;
    private readonly PatchHistoryStore _history;
    private readonly TransactionalPackageInstaller _installer;

    private sealed class FakeDiscovery(InstalledApp app) : IAppDiscoveryService
    {
        public Task<List<InstalledApp>> GetInstalledAppsAsync() => Task.FromResult(new List<InstalledApp> { app });
        public Task RefreshAsync() => Task.CompletedTask;
    }

    public InstallerApplyRollbackTests()
    {
        _appDir = Path.Combine(_root, "app");
        _buildDir = Path.Combine(_root, "build");
        Directory.CreateDirectory(_appDir);
        Directory.CreateDirectory(_buildDir);

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_root, "test.db")}")
            .Options;
        _db = new PatchForgeDbContext(options);
        DatabaseInitializer.Initialize(_db);

        _trust = new PackageTrustService(_db, _signing);
        _repo = new LocalPatchRepository(_db, new ZipPackageReader(_signing), Path.Combine(_root, "repo"));
        _backups = new BackupManager(_db, Path.Combine(_root, "backups"));
        _history = new PatchHistoryStore(_db);
        var app = new InstalledApp(AppId, "Test App", "1.5.0", "Test", _appDir, Path.Combine(_appDir, "app.exe"), false);

        _installer = new TransactionalPackageInstaller(
            _repo, new DependencyResolver(), new ManifestValidator(), new CompatibilityDetector(),
            _backups, _history, new FakeDiscovery(app), _trust);
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }

    // ---------- helpers ----------

    private string AppFile(string relativePath) => Path.Combine(_appDir, relativePath);

    private void WriteAppFile(string relativePath, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(AppFile(relativePath))!);
        File.WriteAllText(AppFile(relativePath), content);
    }

    private static string Sha256(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    private static PatchFile Replace(string path, string? expectedOriginal = null) =>
        new(path, expectedOriginal is null ? "" : Sha256(expectedOriginal), null, 0, null, PatchOperation.Replace);

    private async Task<string> BuildPackageAsync(
        string id,
        PatchFile[] files,
        Dictionary<string, string>? payload = null,
        KeyPair? signer = null,
        PatchHook[]? hooks = null,
        string[]? dependencies = null)
    {
        var manifest = new PatchManifest(
            Id: id, Name: $"Package {id}", Version: "1.0.0", Category: PatchCategory.Customization,
            Description: "Test", Author: "Test", SourceUrl: null,
            TargetAppId: AppId, TargetAppName: "Test App", MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Dependencies: dependencies ?? [], Conflicts: [], Files: files, Hooks: hooks ?? [],
            ConfigSchema: null!, ManifestHash: "", CreatedAt: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), License: "MIT");
        manifest = manifest with { ManifestHash = new ManifestValidator().ComputeManifestHash(manifest) };

        var metadata = new PackageMetadata(
            PackageId: id, Name: manifest.Name, Version: "1.0.0", Description: "Test", Author: "Test",
            SourceUrl: null, License: "MIT", RequiredPermissions: [], BackupRequired: true,
            RollbackStrategy: "restore-original-file", FormatVersion: "1", CreatedAt: manifest.CreatedAt,
            PackageHash: "", TargetAppIds: [AppId], TargetAppNames: ["Test App"],
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0", Category: PatchCategory.Customization,
            Dependencies: dependencies ?? [], Conflicts: [], PayloadFiles: [], PayloadHashes: new(),
            Signature: null, SignerKeyId: signer?.KeyId, SignatureAlgorithm: signer is null ? null : "ECDsa-P256",
            SignedAt: null);

        var payloadBytes = (payload ?? new()).ToDictionary(p => p.Key, p => Encoding.UTF8.GetBytes(p.Value));
        return await new ZipPackageWriter(_signing).CreatePackageAsync(
            manifest, metadata, payloadBytes, _buildDir, signer?.PrivateKeyBase64);
    }

    private async Task ImportAsync(string packagePath)
    {
        var result = await _repo.ImportPackageAsync(packagePath);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    private static void OverwriteZipEntry(string packagePath, string entryName, string content)
    {
        using var zip = ZipFile.Open(packagePath, ZipArchiveMode.Update);
        zip.GetEntry(entryName)?.Delete();
        using var writer = new StreamWriter(zip.CreateEntry(entryName).Open());
        writer.Write(content);
    }

    private async Task<KeyPair> RegisterTrustedPublisherAsync()
    {
        var keys = _signing.GenerateKeyPair();
        await _trust.RegisterPublisherTrustAsync(keys.KeyId, "Trusted Publisher", PackageTrustLevel.CommunityVerified,
            "test", keys.PublicKeyBase64);
        return keys;
    }

    // ---------- install + rollback ----------

    [Fact]
    public async Task Install_UnsignedWithApproval_ReplacesFileAndRecordsHistory()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-replace", [Replace("config.json", "original")],
            new() { ["config.json"] = "patched" }));

        var result = await _installer.InstallPackageAsync("pkg-replace", AppId, userPreApproved: true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("patched", File.ReadAllText(AppFile("config.json")));
        var history = await _history.GetHistoryForPatchAsync("pkg-replace");
        Assert.Contains(history, h => h.Operation == PatchOperationType.Apply && h.Success);
    }

    [Fact]
    public async Task Install_UnsignedWithoutApproval_IsBlockedAndChangesNothing()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-unapproved", [Replace("config.json")],
            new() { ["config.json"] = "patched" }));

        var result = await _installer.InstallPackageAsync("pkg-unapproved", AppId, userPreApproved: false);

        Assert.False(result.Success);
        Assert.Contains("approval", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("original", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Rollback_AfterInstall_RestoresOriginalAndRecordsHistory()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-rollback", [Replace("config.json")],
            new() { ["config.json"] = "patched" }));
        Assert.True((await _installer.InstallPackageAsync("pkg-rollback", AppId, true)).Success);

        var rollback = await _installer.RollbackInstallationAsync("pkg-rollback");

        Assert.True(rollback.Success, rollback.ErrorMessage);
        Assert.Equal("original", File.ReadAllText(AppFile("config.json")));
        var history = await _history.GetHistoryForPatchAsync("pkg-rollback");
        Assert.Contains(history, h => h.Operation == PatchOperationType.Rollback && h.Success && h.TargetAppId == AppId);
    }

    [Fact]
    public async Task Rollback_WhenNotInstalled_FailsCleanly()
    {
        var result = await _installer.RollbackInstallationAsync("never-installed");

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task Install_WhenAlreadyInstalled_IsRejected()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-twice", [Replace("config.json")],
            new() { ["config.json"] = "patched" }));
        Assert.True((await _installer.InstallPackageAsync("pkg-twice", AppId, true)).Success);

        var second = await _installer.InstallPackageAsync("pkg-twice", AppId, true);

        Assert.False(second.Success);
        Assert.Contains("already installed", second.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Install_ReplaceCreatesNewFile_RollbackDeletesIt()
    {
        await ImportAsync(await BuildPackageAsync("pkg-newfile", [Replace(@"plugins\extra.json")],
            new() { ["plugins/extra.json"] = "new file" }));

        Assert.True((await _installer.InstallPackageAsync("pkg-newfile", AppId, true)).Success);
        Assert.Equal("new file", File.ReadAllText(AppFile(@"plugins\extra.json")));

        Assert.True((await _installer.RollbackInstallationAsync("pkg-newfile")).Success);
        Assert.False(File.Exists(AppFile(@"plugins\extra.json")));
    }

    [Fact]
    public async Task Install_ExpectedHashMismatch_FailsWithoutChangingFiles()
    {
        WriteAppFile("config.json", "a different version");
        await ImportAsync(await BuildPackageAsync("pkg-mismatch", [Replace("config.json", "original")],
            new() { ["config.json"] = "patched" }));

        var result = await _installer.InstallPackageAsync("pkg-mismatch", AppId, true);

        Assert.False(result.Success);
        Assert.Equal("a different version", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Install_SecondFileFailsVerification_FirstFileIsRestored()
    {
        WriteAppFile("a.json", "original a");
        WriteAppFile("b.dat", "no anchor here");
        var patchB = new PatchFile("b.dat", "", "DE AD BE EF", 0, [0x00], PatchOperation.Patch);
        await ImportAsync(await BuildPackageAsync("pkg-partial", [Replace("a.json"), patchB],
            new() { ["a.json"] = "patched a" }));

        var result = await _installer.InstallPackageAsync("pkg-partial", AppId, true);

        Assert.False(result.Success);
        Assert.Equal("original a", File.ReadAllText(AppFile("a.json")));
        Assert.Equal("no anchor here", File.ReadAllText(AppFile("b.dat")));
    }

    [Fact]
    public async Task Install_AnchorPatch_WritesBytesAfterAnchor()
    {
        File.WriteAllBytes(AppFile("game.dat"), [0x01, 0x02, 0xAA, 0xBB, 0x00, 0x00, 0x09]);
        var patch = new PatchFile("game.dat", "", "AA ?? 00", 3, [0x7F], PatchOperation.Patch);
        await ImportAsync(await BuildPackageAsync("pkg-anchor", [patch]));

        var result = await _installer.InstallPackageAsync("pkg-anchor", AppId, true);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(new byte[] { 0x01, 0x02, 0xAA, 0xBB, 0x00, 0x7F, 0x09 }, File.ReadAllBytes(AppFile("game.dat")));
        Assert.True((await _installer.RollbackInstallationAsync("pkg-anchor")).Success);
        Assert.Equal(new byte[] { 0x01, 0x02, 0xAA, 0xBB, 0x00, 0x00, 0x09 }, File.ReadAllBytes(AppFile("game.dat")));
    }

    [Fact]
    public async Task Install_DeleteOperation_RollbackRestoresFile()
    {
        WriteAppFile("telemetry.ini", "enabled=1");
        var delete = new PatchFile("telemetry.ini", "", null, 0, null, PatchOperation.Delete);
        await ImportAsync(await BuildPackageAsync("pkg-delete", [delete]));

        Assert.True((await _installer.InstallPackageAsync("pkg-delete", AppId, true)).Success);
        Assert.False(File.Exists(AppFile("telemetry.ini")));

        Assert.True((await _installer.RollbackInstallationAsync("pkg-delete")).Success);
        Assert.Equal("enabled=1", File.ReadAllText(AppFile("telemetry.ini")));
    }

    [Theory]
    [InlineData(@"..\outside.txt")]
    [InlineData(@"C:\Windows\win.ini")]
    [InlineData("config.json:hidden")]
    public async Task Install_PathOutsideInstallFolder_IsRejected(string relativePath)
    {
        var id = $"pkg-escape-{Math.Abs(relativePath.GetHashCode())}";
        await ImportAsync(await BuildPackageAsync(id,
            [new PatchFile(relativePath, "", null, 0, Encoding.UTF8.GetBytes("x"), PatchOperation.Replace)]));

        var result = await _installer.InstallPackageAsync(id, AppId, true);

        Assert.False(result.Success);
        Assert.False(File.Exists(Path.Combine(_root, "outside.txt")));
    }

    [Fact]
    public async Task Install_HookPatch_IsRefusedWithClearMessage()
    {
        var hook = new PatchHook("user32.dll", "MessageBoxW", HookType.Inline, [0x90], null);
        await ImportAsync(await BuildPackageAsync("pkg-hook", [], hooks: [hook]));

        var result = await _installer.InstallPackageAsync("pkg-hook", AppId, true);

        Assert.False(result.Success);
        Assert.Contains("native", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Install_MissingDependency_IsRejected()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-base", [Replace("base.json")], new() { ["base.json"] = "base" }));
        await ImportAsync(await BuildPackageAsync("pkg-child", [Replace("config.json")],
            new() { ["config.json"] = "patched" }, dependencies: ["pkg-base"]));

        var result = await _installer.InstallPackageAsync("pkg-child", AppId, true);

        Assert.False(result.Success);
        Assert.Contains("pkg-base", result.ErrorMessage);
        Assert.Equal("original", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Reinstall_AfterAppUpdate_RollbackRestoresUpdatedFile()
    {
        WriteAppFile("config.json", "v1");
        await ImportAsync(await BuildPackageAsync("pkg-reinstall", [Replace("config.json")],
            new() { ["config.json"] = "patched" }));

        Assert.True((await _installer.InstallPackageAsync("pkg-reinstall", AppId, true)).Success);
        Assert.True((await _installer.RollbackInstallationAsync("pkg-reinstall")).Success);
        WriteAppFile("config.json", "v2");
        Assert.True((await _installer.InstallPackageAsync("pkg-reinstall", AppId, true)).Success);
        Assert.True((await _installer.RollbackInstallationAsync("pkg-reinstall")).Success);

        Assert.Equal("v2", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Install_JsonMergePatch_MergesSettingsAndRollbackRestores()
    {
        const string original = """{"theme":"light","fontSize":12,"telemetry":true,"ui":{"density":"normal","accent":"blue"}}""";
        WriteAppFile("settings.json", original);
        var patch = Encoding.UTF8.GetBytes("""{"theme":"dark","telemetry":null,"ui":{"accent":"red"}}""");
        await ImportAsync(await BuildPackageAsync("pkg-json",
            [new PatchFile("settings.json", "", null, 0, patch, PatchOperation.Patch)]));

        Assert.True((await _installer.InstallPackageAsync("pkg-json", AppId, true)).Success);
        var merged = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(AppFile("settings.json")))!;

        Assert.Equal("dark", (string?)merged["theme"]);
        Assert.Equal(12, (int?)merged["fontSize"]);
        Assert.Null(merged["telemetry"]);
        Assert.Equal("normal", (string?)merged["ui"]!["density"]);
        Assert.Equal("red", (string?)merged["ui"]!["accent"]);

        Assert.True((await _installer.RollbackInstallationAsync("pkg-json")).Success);
        Assert.Equal(original, File.ReadAllText(AppFile("settings.json")));
    }

    [Fact]
    public async Task Install_FileAlreadyChangedByAnotherInstalledPackage_IsRejected()
    {
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-first", [Replace("config.json")], new() { ["config.json"] = "first" }));
        await ImportAsync(await BuildPackageAsync("pkg-second", [Replace("config.json")], new() { ["config.json"] = "second" }));
        Assert.True((await _installer.InstallPackageAsync("pkg-first", AppId, true)).Success);

        var second = await _installer.InstallPackageAsync("pkg-second", AppId, true);

        Assert.False(second.Success);
        Assert.Contains("pkg-first", second.ErrorMessage);
        Assert.Equal("first", File.ReadAllText(AppFile("config.json")));
    }

    // ---------- integrity + signatures ----------

    [Fact]
    public async Task Install_PayloadAlteredAfterBuild_IsBlocked()
    {
        WriteAppFile("config.json", "original");
        var path = await BuildPackageAsync("pkg-altered", [Replace("config.json")], new() { ["config.json"] = "patched" });
        OverwriteZipEntry(path, "payload/config.json", "malicious");
        await ImportAsync(path);

        var result = await _installer.InstallPackageAsync("pkg-altered", AppId, true);

        Assert.False(result.Success);
        Assert.Equal("original", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Install_SignedByRegisteredPublisher_InstallsWithoutApproval()
    {
        var keys = await RegisterTrustedPublisherAsync();
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-signed", [Replace("config.json")],
            new() { ["config.json"] = "patched" }, signer: keys));

        var trust = await _installer.EvaluateTrustAsync("pkg-signed");
        var result = await _installer.InstallPackageAsync("pkg-signed", AppId, userPreApproved: false);

        Assert.Equal(PackageTrustLevel.CommunityVerified, trust.TrustLevel);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("patched", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Install_SignedPackageTampered_IsBlockedEvenWithApproval()
    {
        var keys = await RegisterTrustedPublisherAsync();
        WriteAppFile("config.json", "original");
        var path = await BuildPackageAsync("pkg-tampered", [Replace("config.json")],
            new() { ["config.json"] = "patched" }, signer: keys);
        // Keep metadata hashes consistent so only the signature can catch it.
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var descriptor = zip.GetEntry("_package.json")!;
            string json;
            using (var reader = new StreamReader(descriptor.Open())) json = reader.ReadToEnd();
            descriptor.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("_package.json").Open());
            writer.Write(json.Replace("patchforge", "tampered!!"));
        }
        await ImportAsync(path);

        var trust = await _installer.EvaluateTrustAsync("pkg-tampered");
        var result = await _installer.InstallPackageAsync("pkg-tampered", AppId, userPreApproved: true);

        Assert.NotNull(trust.SignatureError);
        Assert.False(result.Success);
        Assert.Equal("original", File.ReadAllText(AppFile("config.json")));
    }

    [Fact]
    public async Task Install_SignedByUnregisteredKey_RequiresApproval()
    {
        var stranger = _signing.GenerateKeyPair();
        WriteAppFile("config.json", "original");
        await ImportAsync(await BuildPackageAsync("pkg-stranger", [Replace("config.json")],
            new() { ["config.json"] = "patched" }, signer: stranger));

        var blocked = await _installer.InstallPackageAsync("pkg-stranger", AppId, userPreApproved: false);
        var approved = await _installer.InstallPackageAsync("pkg-stranger", AppId, userPreApproved: true);

        Assert.False(blocked.Success);
        Assert.True(approved.Success, approved.ErrorMessage);
    }

    [Fact]
    public async Task RegisterPublisher_WithKeyThatDoesNotMatchKeyId_Throws()
    {
        var a = _signing.GenerateKeyPair();
        var b = _signing.GenerateKeyPair();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _trust.RegisterPublisherTrustAsync(a.KeyId, "Mismatch", PackageTrustLevel.Official, "test", b.PublicKeyBase64));
    }

    [Fact]
    public async Task DatabaseInitializer_UpgradesDatabaseFrom100()
    {
        var path = Path.Combine(_root, "old.db");
        var options = new DbContextOptionsBuilder<PatchForgeDbContext>().UseSqlite($"Data Source={path}").Options;
        using (var old = new PatchForgeDbContext(options))
        {
            old.Database.EnsureCreated();
            old.Database.ExecuteSqlRaw("ALTER TABLE PublisherTrusts DROP COLUMN PublicKeyPem");
        }

        using var upgraded = new PatchForgeDbContext(options);
        DatabaseInitializer.Initialize(upgraded);
        var keys = _signing.GenerateKeyPair();
        await new PackageTrustService(upgraded, _signing).RegisterPublisherTrustAsync(
            keys.KeyId, "Publisher", PackageTrustLevel.Official, "test", keys.PublicKeyBase64);

        Assert.Equal(keys.PublicKeyBase64, (await upgraded.PublisherTrusts.SingleAsync()).PublicKeyPem);
    }
}
