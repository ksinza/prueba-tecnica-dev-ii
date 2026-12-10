using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Interfaces;

// Los repositorios llaman a SaveChanges: cada método de escritura es una operación completa.
public interface ICategoryRepository
{
    Task<bool> ExistsAsync(int categoryId);
    Task<bool> ExistsByNameAsync(string name);
    Task<Category> AddAsync(Category category);

    // Todas las categorías ordenadas por nombre, solo id y nombre (la proyección evita traer la foto).
    Task<IReadOnlyList<CategoryListItem>> ListAsync();

    // Nombre de categoría -> id, solo para los nombres que existen (sin distinguir mayúsculas).
    Task<IReadOnlyDictionary<string, int>> GetIdsByNamesAsync(IEnumerable<string> names);
}

// Inserta muchos productos de una vez, todo o nada. Recibe una secuencia (no una lista) para que
// el llamador pueda generarlos sobre la marcha y la memoria quede acotada.
public interface IProductBulkWriter
{
    Task<int> WriteAsync(IEnumerable<Product> products, CancellationToken cancellationToken = default);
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
