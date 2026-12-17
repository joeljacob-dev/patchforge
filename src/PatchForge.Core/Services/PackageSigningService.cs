using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IPackageSigningService
{
    /// <summary>
    /// Generates a new ECDSA key pair (P-256 curve) for package signing.
    /// </summary>
    /// <returns>The key pair with public key ID and base64-encoded public/private keys.</returns>
    KeyPair GenerateKeyPair();

    /// <summary>
    /// Signs a package's content hash using the provided private key.
    /// </summary>
    /// <param name="packageHash">SHA-256 hash of the package file (hex-encoded).</param>
    /// <param name="privateKeyBase64">Base64-encoded PEM-encoded EC private key.</param>
    /// <returns>Base64-encoded ECDSA signature.</returns>
    string SignPackageHash(string packageHash, string privateKeyBase64);

    /// <summary>
    /// Verifies a package signature against the signer's public key.
    /// </summary>
    /// <param name="packageHash">SHA-256 hash of the package file (hex-encoded).</param>
    /// <param name="signatureBase64">Base64-encoded ECDSA signature.</param>
    /// <param name="publicKeyBase64">Base64-encoded PEM-encoded EC public key.</param>
    /// <returns>Verification result with signer key ID and validity.</returns>
    SignatureVerificationResult VerifySignature(string packageHash, string signatureBase64, string publicKeyBase64);

    /// <summary>
    /// Computes the ECDSA public key ID (base64-encoded SHA-256 of the public key).
    /// </summary>
    /// <param name="publicKeyBase64">Base64-encoded EC public key (PEM).</param>
    /// <returns>Base64-encoded key ID.</returns>
    string ComputeKeyId(string publicKeyBase64);
}

/// <summary>
/// Represents an ECDSA key pair for package signing.
/// </summary>
public record KeyPair(
    string KeyId,
    string PublicKeyBase64,
    string PrivateKeyBase64,
    string Algorithm = "ECDsa-P256");

public class PackageSigningService : IPackageSigningService
{
    public KeyPair GenerateKeyPair()
    {
        using var algorithm = ECDsa.Create(ECCurve.CreateFromFriendlyName("nistP256"));
        if (algorithm is null)
            throw new CryptographicException("ECDsa algorithm not available on this platform.");

        var privateKeyPem = ExportPrivateKeyPem(algorithm);
        var publicKeyPem = ExportPublicKeyPem(algorithm);
        var keyId = ComputeKeyId(publicKeyPem);

        return new KeyPair(keyId, publicKeyPem, privateKeyPem);
    }

    public string SignPackageHash(string packageHash, string privateKeyPem)
    {
        if (string.IsNullOrWhiteSpace(packageHash))
            throw new ArgumentException("Package hash cannot be empty.", nameof(packageHash));
        if (string.IsNullOrWhiteSpace(privateKeyPem))
            throw new ArgumentException("Private key cannot be empty.", nameof(privateKeyPem));

        using var algorithm = ECDsa.Create();
        if (algorithm is null)
            throw new CryptographicException("ECDsa algorithm not available on this platform.");

        algorithm.ImportFromPem(privateKeyPem);

        var hashBytes = Convert.FromHexString(packageHash);
        var signature = algorithm.SignData(hashBytes, HashAlgorithmName.SHA256);

        return Convert.ToBase64String(signature);
    }

    public SignatureVerificationResult VerifySignature(string packageHash, string signatureBase64, string publicKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(packageHash))
            return new SignatureVerificationResult(false, string.Empty, "Package hash cannot be empty.");
        if (string.IsNullOrWhiteSpace(signatureBase64))
            return new SignatureVerificationResult(false, string.Empty, "Signature cannot be empty.");
        if (string.IsNullOrWhiteSpace(publicKeyBase64))
            return new SignatureVerificationResult(false, string.Empty, "Public key cannot be empty.");

        byte[] signatureBytes;
        byte[] hashBytes;

        try
        {
            signatureBytes = Convert.FromBase64String(signatureBase64);
        }
        catch (FormatException ex)
        {
            return new SignatureVerificationResult(false, string.Empty, "Invalid signature format.");
        }

        try
        {
            hashBytes = Convert.FromHexString(packageHash);
        }
        catch (FormatException ex)
        {
            return new SignatureVerificationResult(false, string.Empty, "Invalid package hash format.");
        }

        var keyId = ComputeKeyId(publicKeyBase64);

        using var algorithm = ECDsa.Create();
        if (algorithm is null)
            return new SignatureVerificationResult(false, keyId, "ECDsa algorithm not available on this platform.");

        try
        {
            algorithm.ImportFromPem(publicKeyBase64);
        }
        catch (CryptographicException ex)
        {
            return new SignatureVerificationResult(false, keyId, $"Invalid public key: {ex.Message}");
        }

        var isValid = algorithm.VerifyData(hashBytes, signatureBytes, HashAlgorithmName.SHA256);

        return new SignatureVerificationResult(isValid, keyId, isValid ? null : "Signature verification failed.");
    }

    public string ComputeKeyId(string publicKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(publicKeyBase64))
            throw new ArgumentException("Public key cannot be empty.", nameof(publicKeyBase64));

        // Handle PEM-encoded keys: extract base64 content between header/footer lines
        var pemContent = publicKeyBase64.Trim();
        if (pemContent.StartsWith("-----BEGIN"))
        {
            var lines = pemContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var base64Lines = lines.Where(l => !l.StartsWith("-----")).ToList();
            publicKeyBase64 = string.Concat(base64Lines);
        }

        byte[] publicKeyBytes;
        try
        {
            publicKeyBytes = Convert.FromBase64String(publicKeyBase64);
        }
        catch (FormatException ex)
        {
            throw new CryptographicException("Invalid public key format.", ex);
        }

        using var sha256 = SHA256.Create();
        var keyHash = sha256.ComputeHash(publicKeyBytes);
        return Convert.ToBase64String(keyHash);
    }

    private static string ExportPrivateKeyPem(ECDsa key)
    {
        var privateKeyBytes = key.ExportECPrivateKey();
        var base64 = Convert.ToBase64String(privateKeyBytes);
        var sb = new StringBuilder();
        sb.AppendLine("-----BEGIN EC PRIVATE KEY-----");
        for (int i = 0; i < base64.Length; i += 64)
        {
            sb.AppendLine(base64.Substring(i, Math.Min(64, base64.Length - i)));
        }
        sb.AppendLine("-----END EC PRIVATE KEY-----");
        return sb.ToString();
    }

    private static string ExportPublicKeyPem(ECDsa key)
    {
        var publicKeyBytes = key.ExportSubjectPublicKeyInfo();
        var base64 = Convert.ToBase64String(publicKeyBytes);
        var sb = new StringBuilder();
        sb.AppendLine("-----BEGIN PUBLIC KEY-----");
        for (int i = 0; i < base64.Length; i += 64)
        {
            sb.AppendLine(base64.Substring(i, Math.Min(64, base64.Length - i)));
        }
        sb.AppendLine("-----END PUBLIC KEY-----");
        return sb.ToString();
    }
}
