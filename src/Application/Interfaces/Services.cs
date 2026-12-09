using PruebaTecnica.Application.Dtos;

namespace PruebaTecnica.Application.Interfaces;

public interface ICategoryService
{
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request);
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
