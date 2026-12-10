using Microsoft.Extensions.Caching.Memory;
using Moq;
using PruebaTecnica.Application.Caching;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Services;
using PruebaTecnica.Domain.Entities;
using PruebaTecnica.Infrastructure.Caching;

namespace PruebaTecnica.Tests.Services;

// Caché del detalle de producto. Los repositorios son Moq; la caché es la real (IMemoryCache),
// salvo en las pruebas que solo verifican qué claves se invalidan (ahí es un Moq de ICacheService).
public class ProductServiceCacheTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICategoryRepository> _categories = new();

    private static Product Sample(int id = 1, string name = "Servidor X") => new()
    {
        ProductId = id,
        ProductName = name,
        CategoryId = 2,
        Category = new Category { CategoryId = 2, CategoryName = "CLOUD" }
    };

    private ProductService ServiceWithRealCache() => new(
        _products.Object,
        _categories.Object,
        new MemoryCacheService(new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 })),
        new CacheOptions());

    // ---- fallo y acierto ----

    [Fact]
    public async Task GetById_CacheMiss_QueriesRepositoryOnceAndStoresTheValue()
    {
        _products.Setup(p => p.GetWithCategoryAsync(1)).ReturnsAsync(Sample());
        var service = ServiceWithRealCache();

        var first = await service.GetByIdAsync(1);
        var second = await service.GetByIdAsync(1); // sale de la caché: prueba de que se guardó

        Assert.Same(first, second);
        _products.Verify(p => p.GetWithCategoryAsync(1), Times.Once);
    }

    [Fact]
    public async Task GetById_CacheHit_DoesNotQueryTheRepository()
    {
        var cached = new ProductDetail { Id = 1, Name = "Guardado" };
        var cache = new Mock<ICacheService>();
        cache.Setup(c => c.GetOrCreateAsync(CacheKeys.Product(1), It.IsAny<Func<Task<ProductDetail?>>>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(cached); // acierto: devuelve el valor sin ejecutar la fábrica
        var service = new ProductService(_products.Object, _categories.Object, cache.Object, new CacheOptions());

        var result = await service.GetByIdAsync(1);

        Assert.Same(cached, result);
        _products.Verify(p => p.GetWithCategoryAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task GetById_UsesKeyAndConfiguredTtl()
    {
        var cache = new Mock<ICacheService>();
        cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(), It.IsAny<Func<Task<ProductDetail?>>>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(new ProductDetail { Id = 7 });
        var service = new ProductService(_products.Object, _categories.Object, cache.Object, new CacheOptions { ProductDetailTtlMinutes = 5 });

        await service.GetByIdAsync(7);

        cache.Verify(c => c.GetOrCreateAsync("product:7", It.IsAny<Func<Task<ProductDetail?>>>(), TimeSpan.FromMinutes(5)), Times.Once);
    }

    // ---- invalidación ----

    [Fact]
    public async Task Update_InvalidatesTheProductKey_AndTheNextReadSeesTheChange()
    {
        var entity = Sample(1, "Viejo");
        _products.Setup(p => p.GetWithCategoryAsync(1)).ReturnsAsync(() => Sample(1, entity.ProductName)); // lee el "estado actual"
        _products.Setup(p => p.GetForUpdateAsync(1)).ReturnsAsync(entity);
        _categories.Setup(c => c.ExistsAsync(2)).ReturnsAsync(true);
        var service = ServiceWithRealCache();

        Assert.Equal("Viejo", (await service.GetByIdAsync(1)).Name);
        await service.UpdateAsync(1, new UpdateProductRequest { Name = "Nuevo", CategoryId = 2, UnitPrice = 1 });
        var after = await service.GetByIdAsync(1);

        Assert.Equal("Nuevo", after.Name);
        _products.Verify(p => p.GetWithCategoryAsync(1), Times.Exactly(2)); // la segunda lectura volvió a la base
    }

    [Fact]
    public async Task Delete_InvalidatesTheProductKey_AndTheNextReadIsNotFound()
    {
        var exists = true;
        _products.Setup(p => p.GetWithCategoryAsync(1)).ReturnsAsync(() => exists ? Sample() : null);
        _products.Setup(p => p.GetForUpdateAsync(1)).ReturnsAsync(Sample());
        _products.Setup(p => p.DeleteAsync(It.IsAny<Product>())).Callback(() => exists = false).Returns(Task.CompletedTask);
        var service = ServiceWithRealCache();

        await service.GetByIdAsync(1); // queda en caché
        await service.DeleteAsync(1);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(1)); // no sirve el valor viejo
    }

    [Fact]
    public async Task Update_And_Delete_RemoveExactlyThatProductKey()
    {
        _products.Setup(p => p.GetForUpdateAsync(5)).ReturnsAsync(Sample(5));
        _categories.Setup(c => c.ExistsAsync(2)).ReturnsAsync(true);
        var cache = new Mock<ICacheService>();
        var service = new ProductService(_products.Object, _categories.Object, cache.Object, new CacheOptions());

        await service.UpdateAsync(5, new UpdateProductRequest { Name = "X", CategoryId = 2 });
        await service.DeleteAsync(5);

        cache.Verify(c => c.RemoveAsync("product:5"), Times.Exactly(2));
        cache.Verify(c => c.RemoveAsync(It.Is<string>(k => k != "product:5")), Times.Never);
    }

    [Fact]
    public async Task Update_WhenProductDoesNotExist_DoesNotTouchTheCache()
    {
        _products.Setup(p => p.GetForUpdateAsync(9)).ReturnsAsync((Product?)null);
        var cache = new Mock<ICacheService>();
        var service = new ProductService(_products.Object, _categories.Object, cache.Object, new CacheOptions());

        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateAsync(9, new UpdateProductRequest { Name = "X", CategoryId = 2 }));

        cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Create_DoesNotTouchTheCache()
    {
        _categories.Setup(c => c.ExistsAsync(2)).ReturnsAsync(true);
        _products.Setup(p => p.AddAsync(It.IsAny<Product>())).ReturnsAsync((Product p) => { p.ProductId = 3; return p; });
        _products.Setup(p => p.GetWithCategoryAsync(3)).ReturnsAsync(Sample(3));
        var cache = new Mock<ICacheService>();
        var service = new ProductService(_products.Object, _categories.Object, cache.Object, new CacheOptions());

        var created = await service.CreateAsync(new CreateProductRequest { Name = "Nuevo", CategoryId = 2, UnitPrice = 1 });

        Assert.Equal(3, created.Id);
        cache.VerifyNoOtherCalls(); // ni lee ni escribe ni borra
    }

    // ---- no encontrado ----

    [Fact]
    public async Task GetById_NotFound_IsNotCached_SoTheRepositoryIsQueriedEveryTime()
    {
        _products.Setup(p => p.GetWithCategoryAsync(404)).ReturnsAsync((Product?)null);
        var service = ServiceWithRealCache();

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(404));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(404));

        _products.Verify(p => p.GetWithCategoryAsync(404), Times.Exactly(2));
    }

    [Fact]
    public async Task GetById_ProductCreatedAfterAMiss_IsFoundOnTheNextRead()
    {
        var exists = false;
        _products.Setup(p => p.GetWithCategoryAsync(8)).ReturnsAsync(() => exists ? Sample(8) : null);
        var service = ServiceWithRealCache();

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(8));
        exists = true;

        Assert.Equal(8, (await service.GetByIdAsync(8)).Id);
    }
}
