using System.Net;
using PruebaTecnica.Application.Dtos;

namespace PruebaTecnica.Tests.Integration;

// Listado contra MySQL real, con siete productos conocidos (ordenados por id en la lista):
//   A  Servidor Dell R750      SERVIDORES  4500.50  activo
//   B  Servidor HP DL380       SERVIDORES  3200.00  activo
//   C  servidor dell R650      SERVIDORES  2800.00  descontinuado   (minúsculas a propósito)
//   D  Plan Cloud Básico       CLOUD         99.90  activo
//   E  Plan Cloud Premium      CLOUD        450.00  activo
//   F  Plan Cloud Empresarial  CLOUD       1200.00  descontinuado
//   G  Switch Cisco            SERVIDORES   150.00  activo
[Collection(IntegrationCollection.Name)]
public class ProductListingIntegrationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private sealed record Seeded(HttpClient Client, CategoryResponse Servers, CategoryResponse Cloud, ProductDetail[] Products);

    private async Task<Seeded> SeedAsync()
    {
        var client = await Fixture.CreateAuthenticatedClientAsync();
        var servers = await CreateCategoryAsync(client, "SERVIDORES");
        var cloud = await CreateCategoryAsync(client, "CLOUD");

        // Se crean en orden: así el orden por id coincide con A..G.
        var products = new[]
        {
            await CreateProductAsync(client, "Servidor Dell R750", servers.Id, 4500.50m),
            await CreateProductAsync(client, "Servidor HP DL380", servers.Id, 3200.00m),
            await CreateProductAsync(client, "servidor dell R650", servers.Id, 2800.00m, discontinued: true),
            await CreateProductAsync(client, "Plan Cloud Básico", cloud.Id, 99.90m),
            await CreateProductAsync(client, "Plan Cloud Premium", cloud.Id, 450.00m),
            await CreateProductAsync(client, "Plan Cloud Empresarial", cloud.Id, 1200.00m, discontinued: true),
            await CreateProductAsync(client, "Switch Cisco", servers.Id, 150.00m)
        };
        return new Seeded(client, servers, cloud, products);
    }

    private static async Task<PagedResult<ProductListItem>> ListAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/Products?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<PagedResult<ProductListItem>>(response);
    }

    // Los productos del resultado, representados por su letra (A..G), para que las aserciones se lean fácil.
    private static string Letters(PagedResult<ProductListItem> page, ProductDetail[] seeded) =>
        string.Concat(page.Items.Select(item => (char)('A' + Array.FindIndex(seeded, p => p.Id == item.Id))));

    [Fact]
    public async Task List_Pagination_ReportsTotalCountAndTotalPages_AndOrdersById()
    {
        var s = await SeedAsync();

        var page1 = await ListAsync(s.Client, "page=1&pageSize=3");
        var page2 = await ListAsync(s.Client, "page=2&pageSize=3");
        var page3 = await ListAsync(s.Client, "page=3&pageSize=3");
        var beyond = await ListAsync(s.Client, "page=4&pageSize=3");

        Assert.All(new[] { page1, page2, page3, beyond }, p =>
        {
            Assert.Equal(7, p.TotalCount);
            Assert.Equal(3, p.TotalPages); // 7 productos en páginas de 3 = 3 páginas
            Assert.Equal(3, p.PageSize);
        });
        Assert.Equal("ABC", Letters(page1, s.Products));
        Assert.Equal("DEF", Letters(page2, s.Products));
        Assert.Equal("G", Letters(page3, s.Products));   // la última página trae el resto
        Assert.Empty(beyond.Items);                      // una página más allá: vacía, sin error
    }

    [Fact]
    public async Task List_WithoutFilters_ReturnsEverythingWithDefaultPageSize()
    {
        var s = await SeedAsync();

        var all = await ListAsync(s.Client, "");

        Assert.Equal(7, all.TotalCount);
        Assert.Equal(1, all.TotalPages);
        Assert.Equal(1, all.Page);
        Assert.Equal(20, all.PageSize);
        Assert.Equal("ABCDEFG", Letters(all, s.Products));
        Assert.Equal("SERVIDORES", all.Items[0].CategoryName);
    }

    [Fact]
    public async Task List_SearchByName_IsCaseInsensitive()
    {
        var s = await SeedAsync();

        var upper = await ListAsync(s.Client, "search=DELL");
        var lower = await ListAsync(s.Client, "search=dell");

        Assert.Equal("AC", Letters(upper, s.Products)); // "Dell" y "dell" aparecen con cualquier mayúscula/minúscula
        Assert.Equal("AC", Letters(lower, s.Products));
        Assert.Equal(2, upper.TotalCount);
        Assert.Equal(1, upper.TotalPages);
    }

    [Fact]
    public async Task List_FilterByCategory()
    {
        var s = await SeedAsync();

        var cloud = await ListAsync(s.Client, $"categoryId={s.Cloud.Id}");
        var servers = await ListAsync(s.Client, $"categoryId={s.Servers.Id}");

        Assert.Equal("DEF", Letters(cloud, s.Products));
        Assert.Equal(3, cloud.TotalCount);
        Assert.Equal("ABCG", Letters(servers, s.Products));
        Assert.Equal(4, servers.TotalCount);
    }

    [Fact]
    public async Task List_FilterByPriceRange_IncludesBothLimits()
    {
        var s = await SeedAsync();

        var range = await ListAsync(s.Client, "minPrice=450&maxPrice=3200"); // E vale justo 450 y B justo 3200
        var onlyMin = await ListAsync(s.Client, "minPrice=3000");
        var onlyMax = await ListAsync(s.Client, "maxPrice=150");

        Assert.Equal("BCEF", Letters(range, s.Products));
        Assert.Equal(4, range.TotalCount);
        Assert.Equal("AB", Letters(onlyMin, s.Products));
        Assert.Equal("DG", Letters(onlyMax, s.Products));
    }

    [Fact]
    public async Task List_FilterByStatus_ActiveAndDiscontinued()
    {
        var s = await SeedAsync();

        var discontinued = await ListAsync(s.Client, "discontinued=true");
        var active = await ListAsync(s.Client, "discontinued=false");

        Assert.Equal("CF", Letters(discontinued, s.Products));
        Assert.Equal(2, discontinued.TotalCount);
        Assert.Equal("ABDEG", Letters(active, s.Products));
        Assert.Equal(5, active.TotalCount);
    }

    [Fact]
    public async Task List_CombinedFilters_AndPaginationOverTheFilteredSet()
    {
        var s = await SeedAsync();

        // búsqueda + estado + precio mínimo + categoría a la vez: servidores activos de 3000 o más
        var combined = await ListAsync(s.Client, $"search=servidor&discontinued=false&minPrice=3000&categoryId={s.Servers.Id}");
        var paged = await ListAsync(s.Client, $"categoryId={s.Servers.Id}&pageSize=3&page=2");

        Assert.Equal("AB", Letters(combined, s.Products));
        Assert.Equal(2, combined.TotalCount);

        // 4 servidores en páginas de 3: la segunda página trae solo el último (G) y el total sigue siendo 4.
        Assert.Equal("G", Letters(paged, s.Products));
        Assert.Equal(4, paged.TotalCount);
        Assert.Equal(2, paged.TotalPages);
    }

    [Fact]
    public async Task List_FilterThatMatchesNothing_ReturnsEmptyWithZeroTotals()
    {
        var s = await SeedAsync();

        var none = await ListAsync(s.Client, "search=no-existe-ninguno");

        Assert.Empty(none.Items);
        Assert.Equal(0, none.TotalCount);
        Assert.Equal(0, none.TotalPages);
    }

    [Fact]
    public async Task List_MinPriceGreaterThanMaxPrice_Returns400()
    {
        var s = await SeedAsync();

        var response = await s.Client.GetAsync("/Products?minPrice=500&maxPrice=100");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
