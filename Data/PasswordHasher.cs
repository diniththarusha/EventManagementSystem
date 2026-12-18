using System.Security.Cryptography;
using System.Text;

namespace EventManagementSystem.Data;

/// <summary>
/// Password hashing with transparent migration from the legacy unsalted SHA-256 format.
/// BCrypt hashes are 60 characters, fitting the existing 64-character SHA-256 storage
/// width without requiring a database schema change.
/// </summary>
public static class PasswordHasher
{
    private const int WorkFactor = 12;
    private const int LegacyHashLength = 64;

    public static string Hash(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        if (Encoding.UTF8.GetByteCount(plainText) > 72)
        {
            throw new ArgumentException("Passwords must be no longer than 72 UTF-8 bytes.", nameof(plainText));
        }

        return BCrypt.Net.BCrypt.HashPassword(plainText, workFactor: WorkFactor);
    }

    public static bool Verify(string plainText, string storedHash)
    {
        if (string.IsNullOrEmpty(plainText) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        if (IsLegacySha256Hash(storedHash))
        {
            var expected = Convert.FromHexString(storedHash);
            var actual = SHA256.HashData(Encoding.UTF8.GetBytes(plainText));
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(plainText, storedHash);
        }
        catch (ArgumentException)
        {
            // Malformed or unsupported stored hashes must never authenticate.
            return false;
        }
    }

    /// <summary>True when a verified legacy hash should be upgraded after login.</summary>
    public static bool NeedsRehash(string storedHash) => IsLegacySha256Hash(storedHash);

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
