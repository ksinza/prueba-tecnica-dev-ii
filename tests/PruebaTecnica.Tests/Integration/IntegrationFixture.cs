using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using PruebaTecnica.Application.Dtos;
using Testcontainers.MySql;

namespace PruebaTecnica.Tests.Integration;

// La API real (WebApplicationFactory<Program>) apuntando a la base del contenedor de pruebas.
// Se sobrescribe la configuración con UseSetting: no se toca ningún archivo versionado.
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:Key", IntegrationFixture.JwtKey);
        builder.UseSetting("Seed:Username", IntegrationFixture.SeedUsername);
        builder.UseSetting("Seed:Password", IntegrationFixture.SeedPassword);
    }
}

// Se crea UNA vez para toda la colección "Integration" (ver IntegrationCollection): arranca un contenedor
// MySQL 8.0 y la API contra él. Arrancar un contenedor tarda segundos; hacerlo por prueba sería inviable.
public class IntegrationFixture : IAsyncLifetime
{
    // Valores solo para pruebas (no son secretos de ningún entorno real).
    public const string JwtKey = "clave-de-firma-solo-para-pruebas-de-integracion-0123456789";
    public const string SeedUsername = "admin-pruebas";
    public const string SeedPassword = "Clave-de-pruebas-123";

    private readonly MySqlContainer _mysql = new MySqlBuilder("mysql:8.0")
        .WithDatabase("pruebatecnica_tests")
        .WithCommand("--local-infile=1") // MySqlBulkCopy necesita local_infile activo en el servidor
        .Build();

    private string? _token;

    public string ConnectionString { get; private set; } = string.Empty;

    public ApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _mysql.StartAsync(); // puerto aleatorio del host: no choca con ningún MySQL local

        // AllowLoadLocalInfile=true: el cliente también debe permitir LOAD DATA LOCAL INFILE.
        ConnectionString = _mysql.GetConnectionString() + ";AllowLoadLocalInfile=true";

        Factory = new ApiFactory(ConnectionString);
        _ = Factory.Server; // arranca la API: aplica las migraciones y crea el usuario semilla en la base del contenedor

        // Guardia: las pruebas BORRAN filas. Si alguna variable de entorno o archivo hiciera ganar otra cadena de
        // conexión (por ejemplo la de la base de desarrollo), se aborta antes de borrar nada.
        var actual = Factory.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:Default"];
        if (actual != ConnectionString)
        {
            throw new InvalidOperationException(
                "La API no está usando la base del contenedor de pruebas; se aborta para no borrar datos de otra base.");
        }
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _mysql.DisposeAsync();
    }

    // Aislamiento entre pruebas: cada una empieza con Products y Categories vacías. Users no se toca
    // (el usuario semilla se crea una sola vez al arrancar la API). Primero Products por la clave foránea.
    public async Task ResetDatabaseAsync()
    {
        await using var connection = new MySqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Products; DELETE FROM Categories;";
        await command.ExecuteNonQueryAsync();
    }

    // Ejecuta una consulta que devuelve un solo número (por ejemplo un COUNT) directamente contra MySQL.
    public async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new MySqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new MySqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public HttpClient CreateAnonymousClient() => Factory.CreateClient();

    // Cliente con un token REAL: se obtiene una vez haciendo login contra la API (y se reutiliza: expira en 60 min).
    // Opcionalmente sobre otra fábrica derivada de la principal (misma clave de firma, así el mismo token sirve).
    public async Task<HttpClient> CreateAuthenticatedClientAsync(WebApplicationFactory<Program>? factory = null)
    {
        _token ??= await LoginAsync(Factory.CreateClient(), SeedUsername, SeedPassword);
        var client = (factory ?? Factory).CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return client;
    }

    private static async Task<string> LoginAsync(HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/Auth/login", new LoginRequest { Username = username, Password = password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.Token;
    }
}

// Todas las clases de prueba marcadas con [Collection("Integration")] comparten UNA instancia de la fixture
// y xUnit las ejecuta una tras otra (nunca en paralelo): así comparten la base sin pisarse.
[CollectionDefinition(Name)]
public class IntegrationCollection : ICollectionFixture<IntegrationFixture>
{
    public const string Name = "Integration";
}

public abstract class IntegrationTestBase(IntegrationFixture fixture) : IAsyncLifetime
{
    protected IntegrationFixture Fixture { get; } = fixture;

    // xUnit crea una instancia nueva de la clase por cada prueba y llama a esto antes de ella.
    public Task InitializeAsync() => Fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<T>();
        return body ?? throw new InvalidOperationException("La respuesta no tenía cuerpo.");
    }

    protected static async Task<CategoryResponse> CreateCategoryAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/Category", new CreateCategoryRequest { Name = name });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<CategoryResponse>(response);
    }

    protected static async Task<ProductDetail> CreateProductAsync(
        HttpClient client, string name, int categoryId, decimal price, bool discontinued = false)
    {
        var response = await client.PostAsJsonAsync("/Product/single", new CreateProductRequest
        {
            Name = name,
            CategoryId = categoryId,
            UnitPrice = price,
            UnitsInStock = 1,
            Discontinued = discontinued
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<ProductDetail>(response);
    }
}
