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

public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly ProductService _service;

    // Con la caché real en memoria: estas pruebas no se ocupan de la caché, solo necesitan que exista.
    public ProductServiceTests() => _service = new ProductService(
        _products.Object,
        _categories.Object,
        new MemoryCacheService(new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 })),
        new CacheOptions());

    private static Product SampleProduct(int id = 1) => new()
    {
        ProductId = id,
        ProductName = "Servidor X",
        CategoryId = 2,
        UnitPrice = 10.5m,
        Category = new Category { CategoryId = 2, CategoryName = "CLOUD", Picture = new byte[] { 9, 8 } }
    };

    // ---- Create ----

    [Fact]
    public async Task Create_ExistingCategory_SavesAndReturnsDetail()
    {
        _categories.Setup(c => c.ExistsAsync(2)).ReturnsAsync(true);
        _products.Setup(p => p.AddAsync(It.IsAny<Product>())).ReturnsAsync((Product p) => { p.ProductId = 5; return p; });
        _products.Setup(p => p.GetWithCategoryAsync(5)).ReturnsAsync(SampleProduct(5));

        var result = await _service.CreateAsync(new CreateProductRequest { Name = " Servidor X ", CategoryId = 2, UnitPrice = 10.5m });

        Assert.Equal(5, result.Id);
        _products.Verify(p => p.AddAsync(It.Is<Product>(x => x.ProductName == "Servidor X" && x.CategoryId == 2)), Times.Once);
    }

    [Fact]
    public async Task Create_MissingCategory_ThrowsValidationAndDoesNotSave()
    {
        _categories.Setup(c => c.ExistsAsync(99)).ReturnsAsync(false);

        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.CreateAsync(new CreateProductRequest { Name = "X", CategoryId = 99 }));

        _products.Verify(p => p.AddAsync(It.IsAny<Product>()), Times.Never);
    }

    // ---- GetById ----

    [Fact]
    public async Task GetById_Found_MapsCategoryWithBase64Picture()
    {
        _products.Setup(p => p.GetWithCategoryAsync(1)).ReturnsAsync(SampleProduct());

        var result = await _service.GetByIdAsync(1);

        Assert.Equal("Servidor X", result.Name);
        Assert.Equal("CLOUD", result.Category.Name);
        Assert.Equal(Convert.ToBase64String(new byte[] { 9, 8 }), result.Category.PictureBase64);
    }

    [Fact]
    public async Task GetById_NotFound_ThrowsNotFound()
    {
        _products.Setup(p => p.GetWithCategoryAsync(404)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(404));
    }

    // ---- Update ----

    [Fact]
    public async Task Update_Existing_CopiesFieldsAndSaves()
    {
        var entity = SampleProduct();
        _products.Setup(p => p.GetForUpdateAsync(1)).ReturnsAsync(entity);
        _categories.Setup(c => c.ExistsAsync(3)).ReturnsAsync(true);

        await _service.UpdateAsync(1, new UpdateProductRequest { Name = "Nuevo", CategoryId = 3, UnitPrice = 99m, Discontinued = true });

        Assert.Equal("Nuevo", entity.ProductName);
        Assert.Equal(3, entity.CategoryId);
        Assert.Equal(99m, entity.UnitPrice);
        Assert.True(entity.Discontinued);
        _products.Verify(p => p.UpdateAsync(entity), Times.Once);
    }

    [Fact]
    public async Task Update_NotFound_ThrowsNotFound()
    {
        _products.Setup(p => p.GetForUpdateAsync(404)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.UpdateAsync(404, new UpdateProductRequest { Name = "X", CategoryId = 2 }));
    }

    [Fact]
    public async Task Update_MissingCategory_ThrowsValidationAndDoesNotSave()
    {
        _products.Setup(p => p.GetForUpdateAsync(1)).ReturnsAsync(SampleProduct());
        _categories.Setup(c => c.ExistsAsync(99)).ReturnsAsync(false);

        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.UpdateAsync(1, new UpdateProductRequest { Name = "X", CategoryId = 99 }));

        _products.Verify(p => p.UpdateAsync(It.IsAny<Product>()), Times.Never);
    }

    // ---- Delete ----

    [Fact]
    public async Task Delete_Existing_Deletes()
    {
        var entity = SampleProduct();
        _products.Setup(p => p.GetForUpdateAsync(1)).ReturnsAsync(entity);

        await _service.DeleteAsync(1);

        _products.Verify(p => p.DeleteAsync(entity), Times.Once);
    }

    [Fact]
    public async Task Delete_NotFound_ThrowsNotFound()
    {
        _products.Setup(p => p.GetForUpdateAsync(404)).ReturnsAsync((Product?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(404));
        _products.Verify(p => p.DeleteAsync(It.IsAny<Product>()), Times.Never);
    }

    // ---- Search (paginación y filtros) ----

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(45, 20, 3)]
    [InlineData(100, 10, 10)]
    public async Task Search_ComputesTotalPages(int totalCount, int pageSize, int expectedPages)
    {
        _products.Setup(p => p.SearchAsync(It.IsAny<ProductQuery>()))
            .ReturnsAsync((new List<ProductListItem>(), totalCount));

        var result = await _service.SearchAsync(new ProductQuery { Page = 1, PageSize = pageSize });

        Assert.Equal(totalCount, result.TotalCount);
        Assert.Equal(expectedPages, result.TotalPages);
        Assert.Equal(pageSize, result.PageSize);
    }

    [Fact]
    public async Task Search_ReturnsItemsAndPageFromRepository()
    {
        var items = new List<ProductListItem> { new() { Id = 1, Name = "A" }, new() { Id = 2, Name = "B" } };
        _products.Setup(p => p.SearchAsync(It.IsAny<ProductQuery>())).ReturnsAsync((items, 42));

        var result = await _service.SearchAsync(new ProductQuery { Page = 3, PageSize = 2 });

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(3, result.Page);
        Assert.Equal(21, result.TotalPages);
    }

    [Fact]
    public async Task Search_PassesAllFiltersToRepository()
    {
        ProductQuery? received = null;
        _products.Setup(p => p.SearchAsync(It.IsAny<ProductQuery>()))
            .Callback<ProductQuery>(q => received = q)
            .ReturnsAsync((new List<ProductListItem>(), 0));
        var query = new ProductQuery { Search = "serv", CategoryId = 2, MinPrice = 5, MaxPrice = 50, Discontinued = false };

        await _service.SearchAsync(query);

        Assert.Same(query, received);
    }

    [Fact]
    public async Task Search_MinPriceGreaterThanMaxPrice_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.SearchAsync(new ProductQuery { MinPrice = 100, MaxPrice = 10 }));

        _products.Verify(p => p.SearchAsync(It.IsAny<ProductQuery>()), Times.Never);
    }
}
