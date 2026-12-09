using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using PruebaTecnica.Infrastructure.Security;

namespace PruebaTecnica.Tests.Security;

public class TokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2030, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly JwtOptions Options = new()
    {
        Issuer = "emisor-test",
        Audience = "audiencia-test",
        Key = "clave-de-prueba-con-mas-de-32-caracteres-123",
        ExpiryMinutes = 60
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static TokenService CreateService(JwtOptions? options = null) =>
        new(options ?? Options, new FixedClock(Now));

    [Fact]
    public void CreateToken_ContainsSubAndUniqueNameClaims()
    {
        var result = CreateService().CreateToken(42, "kevin");

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.Equal("42", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("kevin", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.UniqueName).Value);
    }

    [Fact]
    public void CreateToken_UsesHs256AndConfiguredIssuerAndAudience()
    {
        var result = CreateService().CreateToken(1, "u");

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
        Assert.Equal("emisor-test", jwt.Issuer);
        Assert.Contains("audiencia-test", jwt.Audiences);
    }

    [Fact]
    public void CreateToken_ExpiresAfterConfiguredMinutes()
    {
        var result = CreateService().CreateToken(1, "u");

        var expected = Now.UtcDateTime.AddMinutes(60);
        Assert.Equal(expected, result.ExpiresAt);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        Assert.Equal(expected, jwt.ValidTo); // el 'exp' del token coincide con expiresAt
    }

    [Fact]
    public void CreateToken_UsesShorterExpiryWhenConfigured()
    {
        var options = new JwtOptions { Issuer = "i", Audience = "a", Key = Options.Key, ExpiryMinutes = 1 };

        var result = CreateService(options).CreateToken(1, "u");

        Assert.Equal(Now.UtcDateTime.AddMinutes(1), result.ExpiresAt);
    }

    [Fact]
    public void CreateToken_SignatureValidatesWithTheSameKeyAndFailsWithAnother()
    {
        var token = CreateService().CreateToken(1, "u").Token;
        var handler = new JwtSecurityTokenHandler();

        TokenValidationParameters Parameters(string key) => new()
        {
            ValidIssuer = "emisor-test",
            ValidAudience = "audiencia-test",
            IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(key)),
            ValidateLifetime = false
        };

        handler.ValidateToken(token, Parameters(Options.Key), out _); // no lanza
        Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(token, Parameters("otra-clave-distinta-de-mas-de-32-caracteres-xyz"), out _));
    }
}
