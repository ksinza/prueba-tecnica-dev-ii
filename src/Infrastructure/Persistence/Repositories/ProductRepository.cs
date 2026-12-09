using Microsoft.EntityFrameworkCore;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Mappings;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence.Repositories;

public class ProductRepository(AppDbContext db) : IProductRepository
{
    public async Task<(IReadOnlyList<ProductListItem> Items, int TotalCount)> SearchAsync(ProductQuery query)
    {
        var products = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            products = products.Where(p => p.ProductName.Contains(query.Search));
        }
        if (query.CategoryId is not null)
        {
            products = products.Where(p => p.CategoryId == query.CategoryId);
        }
        if (query.MinPrice is not null)
        {
            products = products.Where(p => p.UnitPrice >= query.MinPrice);
        }
        if (query.MaxPrice is not null)
        {
            products = products.Where(p => p.UnitPrice <= query.MaxPrice);
        }
        if (query.Discontinued is not null)
        {
            products = products.Where(p => p.Discontinued == query.Discontinued);
        }

        var totalCount = await products.CountAsync();

        // Orden fijo por ProductId: sin orden estable, Skip/Take puede repetir u omitir filas entre páginas.
        var items = await products
            .OrderBy(p => p.ProductId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(ProductMappings.ToListItem)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Product?> GetWithCategoryAsync(int productId) =>
        db.Products.AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.ProductId == productId);

    public Task<Product?> GetForUpdateAsync(int productId) =>
        db.Products.FirstOrDefaultAsync(p => p.ProductId == productId);

    public async Task<Product> AddAsync(Product product)
    {
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    public async Task UpdateAsync(Product product)
    {
        await db.SaveChangesAsync(); // la entidad ya está seguida por el contexto: basta guardar
    }

    public async Task DeleteAsync(Product product)
    {
        db.Products.Remove(product);
        await db.SaveChangesAsync();
    }
}
