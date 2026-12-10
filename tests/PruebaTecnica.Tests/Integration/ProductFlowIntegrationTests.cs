using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using PruebaTecnica.Application.Caching;
using PruebaTecnica.Application.Dtos;

namespace PruebaTecnica.Tests.Integration;

// Ciclo de vida completo de un producto contra MySQL real y la caché real de la API.
[Collection(IntegrationCollection.Name)]
public class ProductFlowIntegrationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    // Pregunta directamente a la IMemoryCache de la API si hay algo guardado bajo la clave del producto.
    private bool IsCached(int productId) =>
        Fixture.Factory.Services.GetRequiredService<IMemoryCache>().TryGetValue(CacheKeys.Product(productId), out _);

    [Fact]
    public async Task Product_CreateGetUpdateGetDeleteGet_EndToEnd_WithCacheInvalidation()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();
        var category = await CreateCategoryAsync(client, "SERVIDORES");

        // 1. Crear
        var createResponse = await client.PostAsJsonAsync("/Product/single", new CreateProductRequest
        {
            Name = "  Servidor de prueba  ", // con espacios: la API los recorta
            CategoryId = category.Id,
            QuantityPerUnit = "1 unidad",
            UnitPrice = 1234.56m,
            UnitsInStock = 5,
            UnitsOnOrder = 2,
            ReorderLevel = 1,
            Discontinued = false
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await ReadAsync<ProductDetail>(createResponse);
        Assert.EndsWith($"/Products/{created.Id}", createResponse.Headers.Location!.ToString());
        Assert.False(IsCached(created.Id)); // crear no toca la caché
        Assert.Equal(1, await Fixture.ScalarAsync($"SELECT COUNT(*) FROM Products WHERE ProductId = {created.Id} AND ProductName = 'Servidor de prueba'"));

        // 2. Detalle (la primera lectura llena la caché)
        var detail = await ReadAsync<ProductDetail>(await client.GetAsync($"/Products/{created.Id}"));
        Assert.Equal("Servidor de prueba", detail.Name);
        Assert.Equal(1234.56m, detail.UnitPrice);
        Assert.Equal("SERVIDORES", detail.Category.Name);
        Assert.True(IsCached(created.Id));

        // 3. Actualizar: invalida la caché de ese producto
        var updateResponse = await client.PutAsJsonAsync($"/Products/{created.Id}", new UpdateProductRequest
        {
            Name = "Servidor editado",
            CategoryId = category.Id,
            QuantityPerUnit = "2 unidades",
            UnitPrice = 999.99m,
            UnitsInStock = 77,
            UnitsOnOrder = 0,
            ReorderLevel = 3,
            Discontinued = true
        });
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);
        Assert.False(IsCached(created.Id));

        // 4. Detalle: refleja el cambio (no el valor viejo que estaba en la caché)
        var updated = await ReadAsync<ProductDetail>(await client.GetAsync($"/Products/{created.Id}"));
        Assert.Equal("Servidor editado", updated.Name);
        Assert.Equal(999.99m, updated.UnitPrice);
        Assert.Equal(77, updated.UnitsInStock);
        Assert.True(updated.Discontinued);
        Assert.True(IsCached(created.Id));
        Assert.Equal(1, await Fixture.ScalarAsync($"SELECT COUNT(*) FROM Products WHERE ProductId = {created.Id} AND UnitPrice = 999.99 AND Discontinued = 1"));

        // 5. Borrar: invalida la caché
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/Products/{created.Id}")).StatusCode);
        Assert.False(IsCached(created.Id));
        Assert.Equal(0, await Fixture.ScalarAsync($"SELECT COUNT(*) FROM Products WHERE ProductId = {created.Id}"));

        // 6. Detalle: 404, y el 404 no se guarda en la caché
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Products/{created.Id}")).StatusCode);
        Assert.False(IsCached(created.Id));
    }

    [Fact]
    public async Task Product_Create_WithUnknownCategory_Returns400_AndStoresNothing()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/Product/single",
            new CreateProductRequest { Name = "Huérfano", CategoryId = 9999, UnitPrice = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Products"));
    }

    [Fact]
    public async Task Product_Update_And_Delete_OfNonexistentProduct_Return404()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();
        var category = await CreateCategoryAsync(client, "SERVIDORES");

        var update = await client.PutAsJsonAsync("/Products/999999",
            new UpdateProductRequest { Name = "X", CategoryId = category.Id });
        var delete = await client.DeleteAsync("/Products/999999");

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Product_InvalidBody_Returns400WithFieldErrors()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/Product/single",
            new CreateProductRequest { Name = new string('a', 101), CategoryId = 1, UnitPrice = -1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"Name\"", body);      // el formato de validación de ASP.NET con una clave por campo
        Assert.Contains("\"UnitPrice\"", body);
    }
}
