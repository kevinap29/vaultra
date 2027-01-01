using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace VaultraMcp.Core.Common.Security;

public static partial class CryptoTokenHelper
{
    private const int DefaultPbkdf2Iterations = 210_000;
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;

    [GeneratedRegex(@"\b(?:vlt_(?:live|at|rt|sec|code|sess|poll)|cmm_(?:live|at|rt|sec|code|sess|poll)|haspra_(?:live|at|rt|secret|code|poll)|mur_(?:live|at|rt|sec|code|sess|poll))_[A-Za-z0-9_-]{6,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex PrefixedTokenRegex();

    [GeneratedRegex(@"\b(?:ghp|gho|ghu|ghs)_[A-Za-z0-9]{6,}\b|\bgithub_pat_[A-Za-z0-9_]{12,}\b|\bglpat-[A-Za-z0-9_-]{6,}\b|\bsk-(?:proj-|ant-)?[A-Za-z0-9_-]{12,}\b|\bAIza[0-9A-Za-z\-_]{35}\b", RegexOptions.Compiled, 100)]
    private static partial Regex ThirdPartyTokenRegex();

    [GeneratedRegex(@"(?i)(Authorization\s*:\s*Bearer\s+)[^\s""']+", RegexOptions.Compiled, 100)]
    private static partial Regex BearerHeaderRegex();

    [GeneratedRegex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled, 100)]
    private static partial Regex PrivateKeyBlockRegex();

    public static string GenerateToken(string prefix, int randomBytes = 32)
    {
        var bytes = RandomNumberGenerator.GetBytes(randomBytes);
        return prefix + Base64UrlEncode(bytes);
    }

    public static string GenerateShortId(string prefix)
    {
        var bytes = RandomNumberGenerator.GetBytes(8);
        return $"{prefix}_{Convert.ToHexString(bytes).ToLowerInvariant()}";
    }

    public static string Sha256Hex(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputeFingerprint(string value)
    {
        var hex = Sha256Hex(value);
        return $"sha256:{hex[..12]}";
    }

    public static bool FixedTimeEqualsAscii(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    public static bool VerifyPkceS256(string? codeVerifier, string? expectedCodeChallenge)
    {
        if (string.IsNullOrWhiteSpace(codeVerifier) || string.IsNullOrWhiteSpace(expectedCodeChallenge))
        {
            return false;
        }

        if (codeVerifier.Length < 43 || codeVerifier.Length > 128)
        {
            return false;
        }

        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        var computed = Base64UrlEncode(hash);
        return FixedTimeEqualsAscii(computed, expectedCodeChallenge.Trim());
    }

    public static string Base64UrlEncode(ReadOnlySpan<byte> data)
    {
        return Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static string HashPassphrasePbkdf2(string passphrase, int iterations = DefaultPbkdf2Iterations)
    {
        ArgumentException.ThrowIfNullOrEmpty(passphrase);
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var derived = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(passphrase),
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            HashSizeBytes);

        return $"pbkdf2-sha256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(derived)}";
    }

    public static bool VerifyPassphrasePbkdf2(string? passphrase, string? storedHash)
    {
        if (string.IsNullOrEmpty(passphrase) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        var parts = storedHash.Trim().Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], "pbkdf2-sha256", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var iterations) || iterations < 10_000 || iterations > 5_000_000)
        {
            return false;
        }

        byte[] salt;
        byte[] expectedHash;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expectedHash = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length < 8 || expectedHash.Length < 16)
        {
            return false;
        }

        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(passphrase),
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            expectedHash.Length);

        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
    }

    public static string RedactSecrets(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        try
        {
            var result = PrivateKeyBlockRegex().Replace(input, "[REDACTED_PRIVATE_KEY]");
            result = BearerHeaderRegex().Replace(result, "$1[REDACTED_TOKEN]");
            result = PrefixedTokenRegex().Replace(result, "[REDACTED_TOKEN]");
            result = ThirdPartyTokenRegex().Replace(result, "[REDACTED_SECRET]");
            return result;
        }
        catch (RegexMatchTimeoutException)
        {
            return "[REDACTED_ON_TIMEOUT]";
        }
    }
}
