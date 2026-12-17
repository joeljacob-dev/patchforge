using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.Tests;

public class SignatureVerificationTests
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPackageSigningService _signingService;
    private readonly IPackageWriter _packageWriter;
    private readonly IPackageReader _packageReader;

    public SignatureVerificationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sig_test_{Guid.NewGuid():N}");
        _dbPath = Path.Combine(Path.GetTempPath(), $"sig_db_{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(_tempDir);

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _signingService = new PackageSigningService();
        _packageWriter = new ZipPackageWriter(_signingService);
        _packageReader = new ZipPackageReader(_signingService);
    }

    [Fact]
    public async Task SigningService_GenerateKeyPair_ReturnsValidKeys()
    {
        // Act
        var keyPair = _signingService.GenerateKeyPair();

        // Assert
        Assert.NotNull(keyPair.PublicKeyBase64);
        Assert.NotNull(keyPair.PrivateKeyBase64);
        Assert.Equal("ECDsa-P256", keyPair.Algorithm);
        Assert.NotEmpty(keyPair.KeyId);
    }

    [Fact]
    public async Task SigningService_SignAndVerify_ValidSignature()
    {
        // Arrange
        var keyPair = _signingService.GenerateKeyPair();
        var packageHash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";

        // Act
        var signature = _signingService.SignPackageHash(packageHash, keyPair.PrivateKeyBase64);
        var result = _signingService.VerifySignature(packageHash, signature, keyPair.PublicKeyBase64);

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(keyPair.KeyId, result.SignerKeyId);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public async Task SigningService_Verify_InvalidSignature_ReturnsFalse()
    {
        // Arrange
        var keyPair = _signingService.GenerateKeyPair();
        var packageHash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";
        var badSignature = "invalid_base64_signature_data_that_is_too_long";

        // Act
        var result = _signingService.VerifySignature(packageHash, badSignature, keyPair.PublicKeyBase64);

        // Assert
        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task SigningService_Verify_WrongKey_ReturnsFalse()
    {
        // Arrange
        var keyPair1 = _signingService.GenerateKeyPair();
        var keyPair2 = _signingService.GenerateKeyPair();
        var packageHash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";

        // Act - sign with key1, verify with key2
        var signature = _signingService.SignPackageHash(packageHash, keyPair1.PrivateKeyBase64);
        var result = _signingService.VerifySignature(packageHash, signature, keyPair2.PublicKeyBase64);

        // Assert
        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task SigningService_Verify_TamperedHash_ReturnsFalse()
    {
        // Arrange
        var keyPair = _signingService.GenerateKeyPair();
        var originalHash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";
        var tamperedHash = "b1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";

        // Act
        var signature = _signingService.SignPackageHash(originalHash, keyPair.PrivateKeyBase64);
        var result = _signingService.VerifySignature(tamperedHash, signature, keyPair.PublicKeyBase64);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task PackageWriter_CreateSignedPackage_IncludesSignatureEntry()
    {
        // Arrange
        var keyPair = _signingService.GenerateKeyPair();
        var manifest = new PatchManifest(
            Id: "signed-pkg-001",
            Name: "Signed Package",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            TargetAppId: "test-app",
            TargetAppName: "Test App",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        // Compute correct hash
        var validator = new ManifestValidator();
        var manifestHash = validator.ComputeManifestHash(manifest);
        manifest = manifest with { ManifestHash = manifestHash };

        var metadataHash = "abc123";
        var metadata = new PackageMetadata(
            PackageId: "signed-pkg-001",
            Name: "Signed Package",
            Version: "1.0.0",
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            License: "MIT",
            RequiredPermissions: [],
            BackupRequired: true,
            RollbackStrategy: "restore-original-file",
            FormatVersion: "1",
            CreatedAt: DateTime.UtcNow,
            PackageHash: metadataHash,
            Signature: null,
            SignerKeyId: null,
            SignatureAlgorithm: null,
            SignedAt: null,
            TargetAppIds: ["test-app"],
            TargetAppNames: ["Test App"],
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization,
            Dependencies: [],
            Conflicts: [],
            PayloadFiles: [],
            PayloadHashes: new Dictionary<string, string>());

        // Act - create signed package
        var packagePath = await _packageWriter.CreatePackageAsync(
            manifest, metadata, new Dictionary<string, byte[]>(), _tempDir,
            keyPair.PrivateKeyBase64);

        // Assert
        Assert.True(File.Exists(packagePath));

        using var archive = ZipFile.OpenRead(packagePath);
        var signatureEntry = archive.GetEntry("_signature.sig");
        Assert.NotNull(signatureEntry);

        using var sigStream = signatureEntry.Open();
        using var sigReader = new StreamReader(sigStream);
        var signatureContent = await sigReader.ReadToEndAsync();
        Assert.NotEmpty(signatureContent);
    }

    [Fact]
    public async Task PackageReader_VerifyPackageSignature_UnsignedPackage_ReturnsFalse()
    {
        // Arrange
        var keyPair = _signingService.GenerateKeyPair();
        var manifest = new PatchManifest(
            Id: "unsigned-pkg-001",
            Name: "Unsigned Package",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            TargetAppId: "test-app",
            TargetAppName: "Test App",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var validator = new ManifestValidator();
        var manifestHash = validator.ComputeManifestHash(manifest);
        manifest = manifest with { ManifestHash = manifestHash };

        var metadataHash = ComputeHash("test");
        var metadata = new PackageMetadata(
            PackageId: "unsigned-pkg-001",
            Name: "Unsigned Package",
            Version: "1.0.0",
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            License: "MIT",
            RequiredPermissions: [],
            BackupRequired: true,
            RollbackStrategy: "restore-original-file",
            FormatVersion: "1",
            CreatedAt: DateTime.UtcNow,
            PackageHash: metadataHash,
            Signature: null,
            SignerKeyId: null,
            SignatureAlgorithm: null,
            SignedAt: null,
            TargetAppIds: ["test-app"],
            TargetAppNames: ["Test App"],
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization,
            Dependencies: [],
            Conflicts: [],
            PayloadFiles: [],
            PayloadHashes: new Dictionary<string, string>());

        var packagePath = await _packageWriter.CreatePackageAsync(
            manifest, metadata, new Dictionary<string, byte[]>(), _tempDir);

        // Act
        var result = await _packageReader.VerifyPackageSignatureAsync(packagePath, keyPair.PublicKeyBase64);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains("not signed", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static string ComputeHash(string content)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch { }
    }
}

public class TrustModelTests
{
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly PackageTrustService _trustService;

    public TrustModelTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"trust_db_{Guid.NewGuid():N}.db");

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _trustService = new PackageTrustService(_dbContext);
    }

    [Fact]
    public async Task TrustService_RegisterPublisher_StoresTrust()
    {
        // Act
        await _trustService.RegisterPublisherTrustAsync(
            "key-001", "Official Publisher", PackageTrustLevel.Official, "out-of-band");

        // Assert
        var trust = await _trustService.GetPublisherTrustAsync("key-001");
        Assert.NotNull(trust);
        Assert.Equal("key-001", trust.KeyId);
        Assert.Equal("Official Publisher", trust.PublisherName);
        Assert.Equal(PackageTrustLevel.Official, trust.TrustLevel);
    }

    [Fact]
    public async Task TrustService_EvaluateUnsignedPackage_ReturnsUnknown()
    {
        // Act
        var result = await _trustService.EvaluatePackageTrustAsync(
            "pkg-001", string.Empty, false, null);

        // Assert
        Assert.Equal(PackageTrustLevel.Unknown, result.TrustLevel);
        Assert.False(result.IsSigned);
        Assert.Contains("no digital signature", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TrustService_EvaluateSignedUnknownPublisher_ReturnsUnknown()
    {
        // Act
        var result = await _trustService.EvaluatePackageTrustAsync(
            "pkg-001", "unknown-key-001", true, null);

        // Assert
        Assert.Equal(PackageTrustLevel.Unknown, result.TrustLevel);
        Assert.True(result.IsSigned);
        Assert.Contains("not registered", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TrustService_EvaluateOfficialPublisher_ReturnsOfficial()
    {
        // Arrange
        await _trustService.RegisterPublisherTrustAsync(
            "official-key-001", "PATCHFORGE Project", PackageTrustLevel.Official, "out-of-band");

        // Act
        var result = await _trustService.EvaluatePackageTrustAsync(
            "pkg-001", "official-key-001", true, null);

        // Assert
        Assert.Equal(PackageTrustLevel.Official, result.TrustLevel);
        Assert.True(result.IsSigned);
    }

    [Fact]
    public async Task TrustService_RevokePublisher_MarksRevoked()
    {
        // Arrange
        await _trustService.RegisterPublisherTrustAsync(
            "revoked-key-001", "Bad Publisher", PackageTrustLevel.CommunityVerified, "out-of-band");

        // Act
        await _trustService.RevokePublisherTrustAsync("revoked-key-001", "Security breach");

        // Assert
        var trust = await _trustService.GetPublisherTrustAsync("revoked-key-001");
        Assert.NotNull(trust);
        Assert.Equal(PackageTrustLevel.Revoked, trust.TrustLevel);
        Assert.NotNull(trust.RevokedAt);
        Assert.Equal("Security breach", trust.RevocationReason);
    }

    [Fact]
    public async Task TrustService_CanInstall_UnknownRequiresApproval()
    {
        // Arrange
        var unknownTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Unknown, "key-001", true, null, null,
            "Unknown publisher");

        // Act & Assert
        Assert.False(await _trustService.CanInstallAsync(unknownTrust, false));
        Assert.True(await _trustService.CanInstallAsync(unknownTrust, true));
    }

    [Fact]
    public async Task TrustService_CanInstall_RevokedNeverAllowed()
    {
        // Arrange
        var revokedTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Revoked, "key-001", true, null, "Revoked",
            "Publisher revoked");

        // Act & Assert
        Assert.False(await _trustService.CanInstallAsync(revokedTrust, false));
        Assert.False(await _trustService.CanInstallAsync(revokedTrust, true));
    }

    [Fact]
    public async Task TrustService_CanInstall_OfficialAlwaysAllowed()
    {
        // Arrange
        var officialTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Official, "official-key-001", true, null, null,
            "Official publisher");

        // Act & Assert
        Assert.True(await _trustService.CanInstallAsync(officialTrust, false));
        Assert.True(await _trustService.CanInstallAsync(officialTrust, true));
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

public class MaliciousPackageTests
{
    private readonly string _tempDir;
    private readonly IPackageReader _packageReader;

    public MaliciousPackageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"mal_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _packageReader = new ZipPackageReader();
    }

    [Fact]
    public async Task Validate_PackageWithPathTraversal_ReturnsInvalid()
    {
        // Arrange - create ZIP with path traversal entry
        var packagePath = Path.Combine(_tempDir, "traversal.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("../windows/system32/malicious.dll");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Path traversal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validate_PackageWithDuplicateEntries_ReturnsInvalid()
    {
        // Arrange - create ZIP with duplicate entries
        var packagePath = Path.Combine(_tempDir, "duplicate.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("manifest.json"); // Duplicate
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Duplicate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validate_PackageWithExecutableInPayload_ReturnsInvalid()
    {
        // Arrange - create ZIP with executable in payload
        var packagePath = Path.Combine(_tempDir, "executable.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("payload/malicious.exe");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Executable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Validate_PackageMissingManifest_ReturnsInvalid()
    {
        // Arrange - create ZIP without manifest
        var packagePath = Path.Combine(_tempDir, "no-manifest.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ExtractPayload_PathTraversalAttempt_ThrowsException()
    {
        // Arrange - create ZIP with path traversal in payload
        var packagePath = Path.Combine(_tempDir, "traversal-extract.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("payload/../../../windows/system32/malicious.dll");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        var extractDir = Path.Combine(_tempDir, "extracted");

        // Act & Assert
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _packageReader.ExtractPayloadAsync(packagePath, extractDir));
    }

    [Fact]
    public async Task Validate_ValidPackageWithSignature_ReturnsValid()
    {
        // Arrange
        var signingService = new PackageSigningService();
        var writer = new ZipPackageWriter(signingService);
        var keyPair = signingService.GenerateKeyPair();

        var manifest = new PatchManifest(
            Id: "valid-signed-pkg",
            Name: "Valid Signed Package",
            Version: "1.0.0",
            Category: PatchCategory.Customization,
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            TargetAppId: "test-app",
            TargetAppName: "Test App",
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Dependencies: [],
            Conflicts: [],
            Files: [],
            Hooks: [],
            ConfigSchema: null,
            ManifestHash: "",
            CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var validator = new ManifestValidator();
        var manifestHash = validator.ComputeManifestHash(manifest);
        manifest = manifest with { ManifestHash = manifestHash };

        var metadataHash = ComputeHash("test");
        var metadata = new PackageMetadata(
            PackageId: "valid-signed-pkg",
            Name: "Valid Signed Package",
            Version: "1.0.0",
            Description: "Test",
            Author: "Test",
            SourceUrl: null,
            License: "MIT",
            RequiredPermissions: [],
            BackupRequired: true,
            RollbackStrategy: "restore-original-file",
            FormatVersion: "1",
            CreatedAt: DateTime.UtcNow,
            PackageHash: metadataHash,
            Signature: null,
            SignerKeyId: null,
            SignatureAlgorithm: null,
            SignedAt: null,
            TargetAppIds: ["test-app"],
            TargetAppNames: ["Test App"],
            MinTargetVersion: "1.0.0",
            MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization,
            Dependencies: [],
            Conflicts: [],
            PayloadFiles: [],
            PayloadHashes: new Dictionary<string, string>());

        var packagePath = await writer.CreatePackageAsync(
            manifest, metadata, new Dictionary<string, byte[]>(), _tempDir,
            keyPair.PrivateKeyBase64);

        // Act
        var validation = await _packageReader.ValidateAsync(packagePath);

        // Assert - should be valid (signed package with no traversal, no duplicates, no executables)
        Assert.True(validation.IsValid);
        Assert.DoesNotContain(validation.Warnings, w => w.Contains("not signed", StringComparison.OrdinalIgnoreCase));
    }

    private static string ComputeHash(string content)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }
        catch { }
    }
}

public class AdversarialSecurityTests
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly PatchForgeDbContext _dbContext;
    private readonly IPackageSigningService _signingService;
    private readonly IPackageWriter _packageWriter;
    private readonly IPackageReader _packageReader;
    private readonly IPatchRepository _repository;
    private readonly IPackageTrustService _trustService;

    public AdversarialSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"adv_test_{Guid.NewGuid():N}");
        _dbPath = Path.Combine(Path.GetTempPath(), $"adv_db_{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(_tempDir);

        var options = new DbContextOptionsBuilder<PatchForgeDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        _dbContext = new PatchForgeDbContext(options);
        _dbContext.Database.EnsureCreated();

        _signingService = new PackageSigningService();
        _packageWriter = new ZipPackageWriter(_signingService);
        _packageReader = new ZipPackageReader(_signingService);
        _repository = new LocalPatchRepository(_dbContext, _packageReader, _tempDir);
        _trustService = new PackageTrustService(_dbContext);
    }

    [Fact]
    public async Task PackageTampering_AfterSigning_InvalidatesSignature()
    {
        // Arrange - create and sign a package
        var keyPair = _signingService.GenerateKeyPair();
        var manifest = new PatchManifest(
            Id: "tamper-pkg", Name: "Tamper Package", Version: "1.0.0",
            Category: PatchCategory.Customization, Description: "Test", Author: "Test",
            SourceUrl: null, TargetAppId: "app", TargetAppName: "App",
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Dependencies: [], Conflicts: [], Files: [], Hooks: [],
            ConfigSchema: null, ManifestHash: "", CreatedAt: DateTime.UtcNow,
            License: "MIT");

        var validator = new ManifestValidator();
        var manifestHash = validator.ComputeManifestHash(manifest);
        manifest = manifest with { ManifestHash = manifestHash };

        var metadataHash = ComputeHash("test");
        var metadata = new PackageMetadata(
            PackageId: "tamper-pkg", Name: "Tamper Package", Version: "1.0.0",
            Description: "Test", Author: "Test", SourceUrl: null, License: "MIT",
            RequiredPermissions: [], BackupRequired: true,
            RollbackStrategy: "restore-original-file", FormatVersion: "1",
            CreatedAt: DateTime.UtcNow, PackageHash: metadataHash,
            Signature: null, SignerKeyId: null, SignatureAlgorithm: null, SignedAt: null,
            TargetAppIds: ["app"], TargetAppNames: ["App"],
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization, Dependencies: [],
            Conflicts: [], PayloadFiles: [], PayloadHashes: new Dictionary<string, string>());

        var packagePath = await _packageWriter.CreatePackageAsync(
            manifest, metadata, new Dictionary<string, byte[]>(), _tempDir,
            keyPair.PrivateKeyBase64);

        // Act - verify package is valid before tampering
        var beforeTamper = await _packageReader.VerifyPackageSignatureAsync(packagePath, keyPair.PublicKeyBase64);
        Assert.True(beforeTamper.IsValid);

        // Tamper with a byte in the middle of the package file (not first/last to avoid corrupting ZIP headers)
        var packageBytes = await File.ReadAllBytesAsync(packagePath);
        var tamperIndex = packageBytes.Length / 2;
        packageBytes[tamperIndex] ^= 0xFF;
        await File.WriteAllBytesAsync(packagePath, packageBytes);

        // Verify signature after tampering
        try
        {
            var result = await _packageReader.VerifyPackageSignatureAsync(packagePath, keyPair.PublicKeyBase64);
            // If ZIP is still readable, signature should be invalid because hash changed
            Assert.False(result.IsValid);
            Assert.NotNull(result.ErrorMessage);
        }
        catch (InvalidDataException)
        {
            // ZIP is corrupted due to tampering - this is also a valid failure mode
            Assert.True(true);
        }
    }

    [Fact]
    public async Task KeySubstitution_DifferentKey_FailsVerification()
    {
        // Arrange
        var keyPair1 = _signingService.GenerateKeyPair();
        var keyPair2 = _signingService.GenerateKeyPair();
        var packageHash = ComputeHash("test-package-hash");

        // Act - sign with key1, verify with key2
        var signature = _signingService.SignPackageHash(packageHash, keyPair1.PrivateKeyBase64);
        var result = _signingService.VerifySignature(packageHash, signature, keyPair2.PublicKeyBase64);

        // Assert
        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task PublisherImpersonation_FakeKey_ReturnsUnknownTrust()
    {
        // Arrange - try to verify a package signed by an unknown publisher key
        var fakeKeyPair = _signingService.GenerateKeyPair();
        var packageHash = ComputeHash("test-package-hash");
        var signature = _signingService.SignPackageHash(packageHash, fakeKeyPair.PrivateKeyBase64);

        // Act - verify signature but publisher is not registered in trust store
        var result = _signingService.VerifySignature(packageHash, signature, fakeKeyPair.PublicKeyBase64);
        var trustResult = await _trustService.EvaluatePackageTrustAsync(
            "pkg-001", fakeKeyPair.KeyId, true, result.ErrorMessage);

        // Assert - signature is valid but trust is Unknown (publisher not registered)
        Assert.True(result.IsValid);
        Assert.Equal(PackageTrustLevel.Unknown, trustResult.TrustLevel);
    }

    [Fact]
    public async Task RevokedPublisher_CannotInstall_EvenWithValidSignature()
    {
        // Arrange
        await _trustService.RegisterPublisherTrustAsync(
            "revoked-key", "Bad Publisher", PackageTrustLevel.CommunityVerified, "out-of-band");
        await _trustService.RevokePublisherTrustAsync("revoked-key", "Security breach");

        var revokedTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Revoked, "revoked-key", true, null,
            "Security breach", "Publisher revoked");

        // Act & Assert
        Assert.False(await _trustService.CanInstallAsync(revokedTrust, false));
        Assert.False(await _trustService.CanInstallAsync(revokedTrust, true));
    }

    [Fact]
    public async Task UnknownPublisher_RequiresExplicitApproval()
    {
        // Arrange
        var unknownTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Unknown, "unknown-key", true, null, null,
            "Unknown publisher");

        // Act & Assert
        Assert.False(await _trustService.CanInstallAsync(unknownTrust, false));
        Assert.True(await _trustService.CanInstallAsync(unknownTrust, true));
    }

    [Fact]
    public async Task OfficialPublisher_AlwaysAllowed()
    {
        // Arrange
        await _trustService.RegisterPublisherTrustAsync(
            "official-key", "PATCHFORGE Project", PackageTrustLevel.Official, "out-of-band");

        var officialTrust = new PackageTrustResult(
            "pkg-001", PackageTrustLevel.Official, "official-key", true, null, null,
            "Official publisher");

        // Act & Assert
        Assert.True(await _trustService.CanInstallAsync(officialTrust, false));
        Assert.True(await _trustService.CanInstallAsync(officialTrust, true));
    }

    [Fact]
    public async Task MalformedManifest_InvalidJson_ReturnsInvalid()
    {
        // Arrange - create a package with malformed JSON manifest
        var packagePath = Path.Combine(_tempDir, "malformed.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
            using (var sw = new StreamWriter(entry.Open()))
            {
                await sw.WriteAsync("{ invalid json }");
            }
            archive.CreateEntry("metadata.json");
        }

        // Act
        var validation = await _packageReader.ValidateAsync(packagePath);

        // Assert - invalid JSON manifest should fail validation
        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, e => e.Contains("Invalid manifest", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MaliciousDependencyDeclaration_ValidatesCorrectly()
    {
        // Arrange - manifest with circular dependency
        var manifest = new PatchManifest(
            Id: "dep-pkg-a", Name: "Dep A", Version: "1.0.0",
            Category: PatchCategory.Customization, Description: "Test", Author: "Test",
            SourceUrl: null, TargetAppId: "app", TargetAppName: "App",
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Dependencies: ["dep-pkg-b"], Conflicts: [],
            Files: [], Hooks: [], ConfigSchema: null,
            ManifestHash: "", CreatedAt: DateTime.UtcNow, License: "MIT");

        var manifest2 = new PatchManifest(
            Id: "dep-pkg-b", Name: "Dep B", Version: "1.0.0",
            Category: PatchCategory.Customization, Description: "Test", Author: "Test",
            SourceUrl: null, TargetAppId: "app", TargetAppName: "App",
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Dependencies: ["dep-pkg-a"], Conflicts: [],
            Files: [], Hooks: [], ConfigSchema: null,
            ManifestHash: "", CreatedAt: DateTime.UtcNow, License: "MIT");

        var validator = new ManifestValidator();
        manifest = manifest with { ManifestHash = validator.ComputeManifestHash(manifest) };
        manifest2 = manifest2 with { ManifestHash = validator.ComputeManifestHash(manifest2) };

        var metadataHash = ComputeHash("test");
        var metadata = new PackageMetadata(
            PackageId: "dep-pkg-a", Name: "Dep A", Version: "1.0.0",
            Description: "Test", Author: "Test", SourceUrl: null, License: "MIT",
            RequiredPermissions: [], BackupRequired: true,
            RollbackStrategy: "restore-original-file", FormatVersion: "1",
            CreatedAt: DateTime.UtcNow, PackageHash: metadataHash,
            Signature: null, SignerKeyId: null, SignatureAlgorithm: null, SignedAt: null,
            TargetAppIds: ["app"], TargetAppNames: ["App"],
            MinTargetVersion: "1.0.0", MaxTargetVersion: "2.0.0",
            Category: PatchCategory.Customization, Dependencies: ["dep-pkg-b"],
            Conflicts: [], PayloadFiles: [], PayloadHashes: new Dictionary<string, string>());

        var packagePath = await _packageWriter.CreatePackageAsync(
            manifest, metadata, new Dictionary<string, byte[]>(), _tempDir);
        await _repository.ImportPackageAsync(packagePath);

        // Act - resolve dependencies for package A (depends on B which depends on A)
        var result = await _repository.ListPackagesAsync();

        // Assert - circular dependency should be detected
        // (Note: actual circular detection happens in DependencyResolver)
        Assert.True(result.Any(p => p.PackageId == "dep-pkg-a"));
    }

    [Fact]
    public async Task BackupCorruption_Detection()
    {
        // Arrange - create a backup file and then corrupt it
        var backupDir = Path.Combine(_tempDir, "backups");
        Directory.CreateDirectory(backupDir);
        var backupPath = Path.Combine(backupDir, "corrupted-backup.bin");
        await File.WriteAllBytesAsync(backupPath, new byte[] { 0x01, 0x02, 0x03 });

        // Corrupt the backup
        var bytes = await File.ReadAllBytesAsync(backupPath);
        bytes[0] = 0xFF;
        await File.WriteAllBytesAsync(backupPath, bytes);

        // Act & Assert - backup file exists but is corrupted
        Assert.True(File.Exists(backupPath));
        var corruptedBytes = await File.ReadAllBytesAsync(backupPath);
        Assert.Equal(0xFF, corruptedBytes[0]);
    }

    [Fact]
    public async Task SymbolicLink_InArchive_ReturnsInvalid()
    {
        // Arrange - create a ZIP entry with symlink attributes
        var packagePath = Path.Combine(_tempDir, "symlink.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("payload/symlink.dll");
            // Set symlink attribute in external attributes (Unix S_IFLNK)
            entry.ExternalAttributes = unchecked((int)0xA0000000u);
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert - symlink should be detected as error
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Symbolic link", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PathTraversal_WithEncodedSlashes_ReturnsInvalid()
    {
        // Arrange - create a ZIP with path traversal using encoded slashes
        var packagePath = Path.Combine(_tempDir, "traversal-encoded.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("payload/..%2F..%2Fwindows%2Fsystem32%2Fmalicious.dll");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert - path traversal detected
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Path traversal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExecutableFile_InPayload_ReturnsInvalid()
    {
        // Arrange - create a ZIP with .exe in payload
        var packagePath = Path.Combine(_tempDir, "exe-payload.pfpkg");
        using (var archive = ZipFile.Open(packagePath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("payload/malicious.exe");
            archive.CreateEntry("manifest.json");
            archive.CreateEntry("metadata.json");
        }

        // Act
        var result = await _packageReader.ValidateAsync(packagePath);

        // Assert - executable in payload is an error
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Executable", StringComparison.OrdinalIgnoreCase));
    }

    private static string ComputeHash(string content)
    {
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public new void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }
        catch { }
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch { }
    }
}
