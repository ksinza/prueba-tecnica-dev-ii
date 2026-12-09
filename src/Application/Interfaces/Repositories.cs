using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Interfaces;

// Los repositorios llaman a SaveChanges: cada método de escritura es una operación completa.
public interface ICategoryRepository
{
    Task<bool> ExistsAsync(int categoryId);
    Task<bool> ExistsByNameAsync(string name);
    Task<Category> AddAsync(Category category);
}

public interface IProductRepository
{
    // Devuelve la página de filas ya proyectadas al DTO y el total que cumple los filtros.
    Task<(IReadOnlyList<ProductListItem> Items, int TotalCount)> SearchAsync(ProductQuery query);

    // Sin seguimiento de cambios y con la categoría cargada (para el detalle).
    Task<Product?> GetWithCategoryAsync(int productId);

    // Con seguimiento de cambios (para PUT y DELETE).
    Task<Product?> GetForUpdateAsync(int productId);

    Task<Product> AddAsync(Product product);
    Task UpdateAsync(Product product);
    Task DeleteAsync(Product product);
}
