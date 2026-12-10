using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence.Repositories;

public class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public Task<bool> ExistsAsync(int categoryId) =>
        db.Categories.AnyAsync(c => c.CategoryId == categoryId);

    public Task<bool> ExistsByNameAsync(string name) =>
        db.Categories.AnyAsync(c => c.CategoryName == name);

    public async Task<IReadOnlyDictionary<string, int>> GetIdsByNamesAsync(IEnumerable<string> names)
    {
        var wanted = names.ToList();
        var found = await db.Categories
            .Where(c => wanted.Contains(c.CategoryName))
            .Select(c => new { c.CategoryName, c.CategoryId })
            .ToListAsync();

        return found.ToDictionary(c => c.CategoryName, c => c.CategoryId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<CategoryListItem>> ListAsync() =>
        await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.CategoryName)
            .Select(c => new CategoryListItem { Id = c.CategoryId, Name = c.CategoryName })
            .ToListAsync();

    public async Task<Category> AddAsync(Category category)
    {
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            // Dos peticiones simultáneas con el mismo nombre: la comprobación previa no basta,
            // el índice único es quien decide. Se traduce al mismo error de negocio.
            throw new ConflictException($"Ya existe una categoría llamada '{category.CategoryName}'.");
        }

        return category;
    }
}
