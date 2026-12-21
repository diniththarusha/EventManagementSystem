namespace EventManagementSystem.Models;

/// <summary>Validation helpers for opaque registration QR ticket tokens.</summary>
public static class QrTicketToken
{
    /// <summary>
    /// Current tickets use Guid.ToString("N"): exactly 32 hexadecimal characters.
    /// This validates shape only; the database lookup remains authoritative.
    /// </summary>
    public static bool IsValid(string? token)
        => !string.IsNullOrWhiteSpace(token) && Guid.TryParseExact(token, "N", out _);
}
