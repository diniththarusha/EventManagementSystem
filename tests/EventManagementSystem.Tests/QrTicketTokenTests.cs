using EventManagementSystem.Models;
using Xunit;

namespace EventManagementSystem.Tests;

public class QrTicketTokenTests
{
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789")]
    public void AcceptsGuidNFormatTokens(string token)
    {
        Assert.True(QrTicketToken.IsValid(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("not-a-token")]
    [InlineData("0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdef00")]
    [InlineData("0123456789abcdef0123456789abcdefg")]
    public void RejectsMalformedTokens(string? token)
    {
        Assert.False(QrTicketToken.IsValid(token));
    }
}
