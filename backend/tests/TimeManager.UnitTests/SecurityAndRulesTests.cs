using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Validation;
using TimeManager.Services.Options;
using TimeManager.Services.Security;

namespace TimeManager.UnitTests;

public sealed class SecurityAndRulesTests
{
    [Fact]
    public void Argon2idPasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hasher = new Argon2idPasswordHasher(Microsoft.Extensions.Options.Options.Create(new SecurityOptions
        {
            Argon2MemorySizeKb = 16384,
            Argon2Iterations = 2,
            Argon2DegreeOfParallelism = 1
        }));

        var hash1 = hasher.HashPassword("StrongPass123!");
        var hash2 = hasher.HashPassword("StrongPass123!");

        Assert.StartsWith("$argon2id$", hash1);
        Assert.NotEqual(hash1, hash2); // unique salt per hash
        Assert.True(hasher.VerifyPassword("StrongPass123!", hash1));
        Assert.False(hasher.VerifyPassword("WrongPass123!", hash1));
        Assert.False(hasher.VerifyPassword("StrongPass123!", "not-a-valid-hash"));
    }

    [Fact]
    public void TokenService_GeneratesValidJwtAndDeterministicSha256()
    {
        var tokenService = new TokenService(Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            Issuer = "TestIssuer",
            Audience = "TestAudience",
            SigningKey = "UNIT_TEST_SIGNING_KEY_MUST_BE_AT_LEAST_32_BYTES_LONG!",
            AccessTokenMinutes = 15
        }));

        var user = new User
        {
            Email = "alice@example.com",
            TimeZoneId = "Europe/Berlin"
        };

        var generated = tokenService.GenerateAccessToken(user, DateTimeOffset.UtcNow);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(generated.Token);

        Assert.Equal("TestIssuer", jwt.Issuer);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal("alice@example.com", jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal("Europe/Berlin", jwt.Claims.First(c => c.Type == "tz").Value);

        var raw = tokenService.GenerateOpaqueToken();
        var hashA = tokenService.ComputeSha256Hex(raw);
        var hashB = tokenService.ComputeSha256Hex(raw);

        Assert.Equal(64, hashA.Length);
        Assert.Equal(hashA, hashB);
        Assert.NotEqual(raw, tokenService.GenerateOpaqueToken());
    }

    [Theory]
    [InlineData("#3B82F6", true)]
    [InlineData("#ffffff", true)]
    [InlineData("3B82F6", false)]
    [InlineData("#12345", false)]
    [InlineData("#GGGGGG", false)]
    public void DomainRules_ValidatesHexColor(string input, bool expected)
    {
        Assert.Equal(expected, DomainRules.IsValidHexColor(input));
    }

    [Fact]
    public void DomainRules_ConvertsLocalDateRespectingTimeZone()
    {
        Assert.True(DomainRules.TryResolveTimeZone("Asia/Tokyo", out var tokyo));
        var utc = new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero); // 2026-12-21 03:00 in Tokyo

        Assert.Equal(new DateOnly(2026, 12, 20), DomainRules.ToLocalDate(utc, TimeZoneInfo.Utc));
        Assert.Equal(new DateOnly(2026, 12, 21), DomainRules.ToLocalDate(utc, tokyo));
    }
}
