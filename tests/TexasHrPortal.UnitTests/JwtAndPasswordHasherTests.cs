using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using TexasHrPortal.Domain.Entities;
using TexasHrPortal.Infrastructure.Options;
using TexasHrPortal.Infrastructure.Security;

namespace TexasHrPortal.UnitTests;

public sealed class JwtAndPasswordHasherTests
{
    [Fact]
    public void Pbkdf2PasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.HashPassword("HrAdmin@2026!");

        Assert.StartsWith("PBKDF2$100000$", hash);
        Assert.True(hasher.VerifyPassword("HrAdmin@2026!", hash));
        Assert.False(hasher.VerifyPassword("WrongPassword", hash));
        Assert.False(hasher.VerifyPassword("HrAdmin@2026!", "corrupt-hash"));
    }

    [Fact]
    public void JwtTokenService_IncludesHrRoleAndIdentityClaims()
    {
        var options = Options.Create(new JwtOptions
        {
            Key = "TexasHrPortalUnitTestSecretKey2026!MustBeAtLeast64CharsLongForHmac!",
            Issuer = "texas_hr_portal",
            Audience = "texas_hr_portal_clients",
            ExpiryHours = 4
        });
        var service = new JwtTokenService(options);
        var user = new HrUser
        {
            Id = 42,
            Name = "Fatima HR",
            Email = "fatima@texastravels.com",
            Role = "hr_manager",
            IsActive = true
        };

        var (accessToken, refreshToken) = service.GenerateTokens(user);

        Assert.False(string.IsNullOrWhiteSpace(accessToken));
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));

        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(accessToken);

        Assert.Equal("texas_hr_portal", jwt.Issuer);
        Assert.Contains("texas_hr_portal_clients", jwt.Audiences);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == "42");
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.Role && c.Value == "hr_manager");
        Assert.Contains(jwt.Claims, c => c.Type == "portal" && c.Value == "hr");
    }
}
