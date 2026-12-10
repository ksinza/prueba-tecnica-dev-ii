using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Infrastructure.Security;

namespace PruebaTecnica.Tests.Integration;

// Seguridad con la pipeline REAL de JwtBearer: no se mockea nada. Los tokens "a mano" se firman con la misma
// clave que usa la API (la de la configuración de la prueba), y la API decide si los acepta.
[Collection(IntegrationCollection.Name)]
public class SecurityIntegrationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private JwtOptions Jwt => Fixture.Factory.Services.GetRequiredService<JwtOptions>();

    private string CreateToken(DateTime notBefore, DateTime expires, string? key = null, string? audience = null)
    {
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key ?? IntegrationFixture.JwtKey));
        var token = new JwtSecurityToken(
            issuer: Jwt.Issuer,
            audience: audience ?? Jwt.Audience,
            claims: [new Claim(JwtRegisteredClaimNames.Sub, "1"), new Claim(JwtRegisteredClaimNames.UniqueName, "prueba")],
            notBefore: notBefore,
            expires: expires,
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task<HttpStatusCode> GetProductsAsync(HttpClient client, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Products");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    // ---- sin token: todos los endpoints (salvo el login) responden 401 ----

    [Theory]
    [InlineData("GET", "/Products")]
    [InlineData("GET", "/Products/1")]
    [InlineData("GET", "/Category")]
    [InlineData("POST", "/Category")]
    [InlineData("POST", "/Product")]
    [InlineData("POST", "/Product/single")]
    [InlineData("PUT", "/Products/1")]
    [InlineData("DELETE", "/Products/1")]
    public async Task ProtectedEndpoint_WithoutToken_Returns401(string method, string url)
    {
        var client = Fixture.CreateAnonymousClient();

        using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- tokens inválidos ----

    [Fact]
    public async Task Token_WithTamperedSignature_Returns401()
    {
        var client = Fixture.CreateAnonymousClient();
        var valid = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(30));
        Assert.Equal(HttpStatusCode.OK, await GetProductsAsync(client, valid)); // control: el original sí entra

        // Se cambia el PRIMER carácter de la firma (los últimos de un base64url pueden ser solo relleno).
        var parts = valid.Split('.');
        var changed = parts[2][0] == 'A' ? 'B' : 'A';
        var tampered = $"{parts[0]}.{parts[1]}.{changed}{parts[2][1..]}";

        Assert.Equal(HttpStatusCode.Unauthorized, await GetProductsAsync(client, tampered));
    }

    [Fact]
    public async Task Token_WithTamperedPayload_Returns401()
    {
        var client = Fixture.CreateAnonymousClient();
        var valid = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(30));

        // Se reemplaza el cuerpo por otro usuario conservando la firma original: la firma ya no corresponde.
        var parts = valid.Split('.');
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"sub":"999","unique_name":"intruso"}"""))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        Assert.Equal(HttpStatusCode.Unauthorized, await GetProductsAsync(client, $"{parts[0]}.{payload}.{parts[2]}"));
    }

    [Fact]
    public async Task Token_ExpiredOneMinuteAgo_Returns401_BecauseClockSkewIsZero()
    {
        var client = Fixture.CreateAnonymousClient();

        // Firmado con la clave real y vencido hace SOLO 1 minuto: con la tolerancia por defecto de .NET (5 min)
        // todavía se aceptaría; que dé 401 demuestra que ClockSkew está en cero.
        var expired = CreateToken(DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetProductsAsync(client, expired));
    }

    [Fact]
    public async Task Token_SignedWithAnotherKey_Returns401()
    {
        var client = Fixture.CreateAnonymousClient();
        var foreign = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(30), key: "otra-clave-distinta-de-la-de-la-api-0123456789");

        Assert.Equal(HttpStatusCode.Unauthorized, await GetProductsAsync(client, foreign));
    }

    [Fact]
    public async Task Token_WithWrongAudience_Returns401()
    {
        var client = Fixture.CreateAnonymousClient();
        var token = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(30), audience: "otro-cliente");

        Assert.Equal(HttpStatusCode.Unauthorized, await GetProductsAsync(client, token));
    }

    [Fact]
    public async Task Token_ValidAndSignedWithTheConfiguredKey_Returns200()
    {
        var client = Fixture.CreateAnonymousClient();
        var token = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(30));

        Assert.Equal(HttpStatusCode.OK, await GetProductsAsync(client, token));
    }

    // ---- login ----

    [Fact]
    public async Task Login_WithCorrectCredentials_ReturnsATokenThatWorks()
    {
        var client = Fixture.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/Auth/login",
            new LoginRequest { Username = IntegrationFixture.SeedUsername, Password = IntegrationFixture.SeedPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync<LoginResponse>(response);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
        Assert.Equal(HttpStatusCode.OK, await GetProductsAsync(client, body.Token)); // el token emitido abre endpoints protegidos
    }

    [Fact]
    public async Task Login_WrongPassword_And_UnknownUser_ReturnTheSame401()
    {
        var client = Fixture.CreateAnonymousClient();

        var wrongPassword = await client.PostAsJsonAsync("/Auth/login",
            new LoginRequest { Username = IntegrationFixture.SeedUsername, Password = "contraseña-equivocada" });
        var unknownUser = await client.PostAsJsonAsync("/Auth/login",
            new LoginRequest { Username = "usuario-que-no-existe", Password = IntegrationFixture.SeedPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        // El cuerpo (título y detalle) es idéntico: la respuesta no revela si el usuario existe.
        // (traceId es distinto en cada respuesta, por eso no se compara entero.)
        var a = await ReadAsync<JsonElement>(wrongPassword);
        var b = await ReadAsync<JsonElement>(unknownUser);
        Assert.Equal(a.GetProperty("title").GetString(), b.GetProperty("title").GetString());
        Assert.Equal(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());
    }
}
