using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Domain.Entities;
using PruebaTecnica.Infrastructure.Persistence;

namespace PruebaTecnica.Tests.Integration;

// Carga masiva contra MySQL real con local_infile (MySqlBulkCopy): por la API y con el writer real directamente.
[Collection(IntegrationCollection.Name)]
public class BulkLoadIntegrationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task BulkLoad_ThroughTheApi_Inserts1000Rows_OnlyInTheTwoCategories()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();
        var servers = await CreateCategoryAsync(client, "SERVIDORES");
        var cloud = await CreateCategoryAsync(client, "CLOUD");

        var response = await client.PostAsJsonAsync("/Product", new BulkLoadRequest { Count = 1000 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1000, (await ReadAsync<BulkLoadResponse>(response)).Inserted);
        Assert.Equal(1000, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
        Assert.Equal(0, await Fixture.ScalarAsync(
            $"SELECT COUNT(*) FROM Products WHERE CategoryId NOT IN ({servers.Id}, {cloud.Id})"));
        Assert.Equal(2, await Fixture.ScalarAsync("SELECT COUNT(DISTINCT CategoryId) FROM Products")); // ambas se usan
    }

    [Fact]
    public async Task BulkLoad_WithoutCategories_Returns400_AndInsertsNothing()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/Product", new BulkLoadRequest { Count = 1000 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = (await ReadAsync<JsonElement>(response)).GetProperty("detail").GetString();
        Assert.Contains("SERVIDORES", detail);
        Assert.Contains("CLOUD", detail);
        Assert.Equal(0, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
    }

    [Fact]
    public async Task BulkLoad_WithOnlyOneCategory_Returns400_NamingTheMissingOne()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();
        await CreateCategoryAsync(client, "SERVIDORES");

        var response = await client.PostAsJsonAsync("/Product", new BulkLoadRequest { Count = 1000 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = (await ReadAsync<JsonElement>(response)).GetProperty("detail").GetString();
        Assert.Contains("CLOUD", detail);
        Assert.DoesNotContain("SERVIDORES", detail);
        Assert.Equal(0, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
    }

    // ---- writer real, directamente: atomicidad ----

    // Genera filas y, tras producir 'rowsBeforeFailure', lanza una excepción como si algo fallara a mitad de la carga.
    private static IEnumerable<Product> RowsThenFail(int categoryId, int rowsBeforeFailure)
    {
        for (var i = 0; i < rowsBeforeFailure; i++)
        {
            yield return NewProduct(categoryId, i);
        }

        throw new InvalidOperationException("Fallo simulado a mitad de la carga.");
    }

    private static IEnumerable<Product> Rows(int categoryId, int count) =>
        Enumerable.Range(0, count).Select(i => NewProduct(categoryId, i));

    private static Product NewProduct(int categoryId, int i) => new()
    {
        ProductName = $"ATOMICIDAD-{i}",
        CategoryId = categoryId,
        QuantityPerUnit = "1 unidad",
        UnitPrice = 10m,
        UnitsInStock = 1
    };

    private async Task<int> CreateCategoryRowAsync()
    {
        await Fixture.ExecuteAsync("INSERT INTO Categories (CategoryName) VALUES ('ATOMICIDAD')");
        return (int)await Fixture.ScalarAsync("SELECT CategoryId FROM Categories WHERE CategoryName = 'ATOMICIDAD'");
    }

    [Fact]
    public async Task Writer_TwoBatchesWithoutFailure_InsertsEveryRow()
    {
        // Control de la prueba de rollback: con 60.000 filas (lotes de 50.000 + 10.000) el writer sí inserta todo.
        // Así, si en la prueba siguiente no queda nada, es por el rollback y no porque el writer no funcione.
        var categoryId = await CreateCategoryRowAsync();
        var writer = new MySqlProductBulkWriter(Fixture.ConnectionString);

        var inserted = await writer.WriteAsync(Rows(categoryId, 60_000));

        Assert.Equal(60_000, inserted);
        Assert.Equal(60_000, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
    }

    [Fact]
    public async Task Writer_FailureInTheMiddleOfTheSecondBatch_RollsBackEverything_ZeroRowsRemain()
    {
        var categoryId = await CreateCategoryRowAsync();
        var writer = new MySqlProductBulkWriter(Fixture.ConnectionString);

        // 60.000 filas antes de fallar: el primer lote (50.000) ya se escribió dentro de la transacción;
        // el fallo ocurre mientras se arma el segundo. Todo debe deshacerse.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WriteAsync(RowsThenFail(categoryId, rowsBeforeFailure: 60_000)));

        Assert.Equal(0, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
    }
}
