using PruebaTecnica.Application.Caching;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Mappings;

namespace PruebaTecnica.Application.Services;

public class ProductService(
    IProductRepository products,
    ICategoryRepository categories,
    ICacheService cache,
    CacheOptions cacheOptions) : IProductService
{
    public async Task<PagedResult<ProductListItem>> SearchAsync(ProductQuery query)
    {
        if (query.MinPrice > query.MaxPrice)
        {
            throw new ValidationException("MinPrice no puede ser mayor que MaxPrice.");
        }

        var (items, totalCount) = await products.SearchAsync(query);

        return new PagedResult<ProductListItem>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize)
        };
    }

    // El detalle es lo único que se cachea. Un "no encontrado" no se guarda (la fábrica devuelve null).
    public async Task<ProductDetail> GetByIdAsync(int id) =>
        await cache.GetOrCreateAsync(CacheKeys.Product(id), () => LoadDetailAsync(id), cacheOptions.ProductDetailTtl)
        ?? throw new NotFoundException($"No existe el producto {id}.");

    public async Task<ProductDetail> CreateAsync(CreateProductRequest request)
    {
        await EnsureCategoryExistsAsync(request.CategoryId);

        var saved = await products.AddAsync(request.ToEntity());

        // Se vuelve a leer con la categoría para devolver el mismo DTO que el detalle.
        // Lee directo del repositorio: crear un producto no toca la caché.
        return await LoadDetailAsync(saved.ProductId)
            ?? throw new NotFoundException($"No existe el producto {saved.ProductId}.");
    }

    public async Task UpdateAsync(int id, UpdateProductRequest request)
    {
        var product = await products.GetForUpdateAsync(id)
            ?? throw new NotFoundException($"No existe el producto {id}.");

        await EnsureCategoryExistsAsync(request.CategoryId);

        request.ApplyTo(product);
        await products.UpdateAsync(product);
        await cache.RemoveAsync(CacheKeys.Product(id)); // el detalle guardado ya es viejo
    }

    public async Task DeleteAsync(int id)
    {
        var product = await products.GetForUpdateAsync(id)
            ?? throw new NotFoundException($"No existe el producto {id}.");
        await products.DeleteAsync(product);
        await cache.RemoveAsync(CacheKeys.Product(id));
    }

    private async Task<ProductDetail?> LoadDetailAsync(int id)
    {
        var product = await products.GetWithCategoryAsync(id);
        return product?.ToDetail();
    }

    private async Task EnsureCategoryExistsAsync(int categoryId)
    {
        if (!await categories.ExistsAsync(categoryId))
        {
            throw new ValidationException($"La categoría {categoryId} no existe.");
        }
    }
}
