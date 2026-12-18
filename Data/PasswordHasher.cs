using System.Security.Cryptography;
using System.Text;

namespace EventManagementSystem.Data;

/// <summary>
/// Password hashing with transparent migration from the legacy unsalted SHA-256 format.
/// BCrypt hashes are 60 characters, fitting the legacy 64-character hash width.
/// </summary>
public static class PasswordHasher
{
    private const int WorkFactor = 12;
    private const int LegacyHashLength = 64;
    private const int BCryptMaximumBytes = 72;

    public static string Hash(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        if (Encoding.UTF8.GetByteCount(plainText) > BCryptMaximumBytes)
        {
            throw new ArgumentException("Passwords must not exceed 72 UTF-8 bytes.", nameof(plainText));
        }

        return BCrypt.Net.BCrypt.HashPassword(plainText, workFactor: WorkFactor);
    }

    public static bool Verify(string plainText, string storedHash)
    {
        if (string.IsNullOrEmpty(plainText) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        // Oracle CHAR columns may return right-padded values; remove padding before verification.
        storedHash = storedHash.TrimEnd();

        if (IsLegacySha256Hash(storedHash))
        {
            var expected = Convert.FromHexString(storedHash);
            var actual = SHA256.HashData(Encoding.UTF8.GetBytes(plainText));
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }

        // Reject malformed values before invoking BCrypt; malformed salts can raise
        // SaltParseException rather than ArgumentException.
        if (storedHash.Length != 60
            || !(storedHash.StartsWith("$2a$") || storedHash.StartsWith("$2b$") || storedHash.StartsWith("$2y$")))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(plainText, storedHash);
        }
        catch (Exception ex) when (ex is ArgumentException or BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }

    public static bool NeedsRehash(string storedHash)
        => IsLegacySha256Hash(storedHash?.TrimEnd());

    private static bool IsLegacySha256Hash(string? value)
    {
        if (value is null || value.Length != LegacyHashLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            var isHex = character is >= '0' and <= '9'
                or >= 'a' and <= 'f'
                or >= 'A' and <= 'F';

            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }
}
