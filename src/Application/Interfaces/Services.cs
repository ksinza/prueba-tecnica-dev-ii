using PruebaTecnica.Application.Dtos;

namespace PruebaTecnica.Application.Interfaces;

public interface ICategoryService
{
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request);
    Task<IReadOnlyList<CategoryListItem>> ListAsync();
}

public interface IProductService
{
    Task<PagedResult<ProductListItem>> SearchAsync(ProductQuery query);
    Task<ProductDetail> GetByIdAsync(int id);
    Task<ProductDetail> CreateAsync(CreateProductRequest request);
    Task UpdateAsync(int id, UpdateProductRequest request);
    Task DeleteAsync(int id);
}

public interface IProductBulkLoadService
{
    Task<BulkLoadResponse> LoadAsync(int count, CancellationToken cancellationToken = default);
}

public interface ICacheService
{
    // Devuelve el valor guardado bajo la clave; si no hay, ejecuta la fábrica y lo guarda durante el ttl.
    // Si la fábrica devuelve null (por ejemplo, "no encontrado") NO se guarda nada.
    Task<T?> GetOrCreateAsync<T>(string key, Func<Task<T?>> factory, TimeSpan ttl) where T : class;

    Task RemoveAsync(string key);
}
