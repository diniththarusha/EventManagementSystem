using System.Security.Cryptography;
using System.Text;
using EventManagementSystem.Data;
using Xunit;

namespace EventManagementSystem.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_CreatesBCryptHashThatCanBeVerified()
    {
        const string password = "Strong-Password-2026!";

        var hash = PasswordHasher.Hash(password);

        Assert.Equal(60, hash.Length);
        Assert.StartsWith("$2", hash);
        Assert.True(PasswordHasher.Verify(password, hash));
        Assert.False(PasswordHasher.Verify("incorrect-password", hash));
    }

    [Fact]
    public void Verify_AcceptsLegacySha256Hash()
    {
        const string password = "ExistingUserPassword";
        var legacyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

        Assert.True(PasswordHasher.Verify(password, legacyHash));
        Assert.True(PasswordHasher.NeedsRehash(legacyHash));
        Assert.False(PasswordHasher.Verify("wrong-password", legacyHash));
    }

    [Fact]
    public void Verify_RejectsEmptyAndMalformedHashes()
    {
        Assert.False(PasswordHasher.Verify("", ""));
        Assert.False(PasswordHasher.Verify("password", ""));
        Assert.False(PasswordHasher.Verify("password", "not-a-valid-hash"));
    }

    [Fact]
    public void Hash_RejectsPasswordsOverBcryptByteLimit()
    {
        var password = new string('x', 73);

        Assert.Throws<ArgumentException>(() => PasswordHasher.Hash(password));
    }

    [Fact]
    public void NeedsRehash_IsFalseForNewBcryptHash()
    {
        var hash = PasswordHasher.Hash("Strong-Password-2026!");

        Assert.False(PasswordHasher.NeedsRehash(hash));
    }
}
