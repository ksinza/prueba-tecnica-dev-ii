using System.Linq.Expressions;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Mappings;

public static class ProductMappings
{
    // Expresión (no método) para que EF la traduzca a SQL y solo lea las columnas del DTO.
    public static readonly Expression<Func<Product, ProductListItem>> ToListItem = p => new ProductListItem
    {
        Id = p.ProductId,
        Name = p.ProductName,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.CategoryName,
        QuantityPerUnit = p.QuantityPerUnit,
        UnitPrice = p.UnitPrice,
        UnitsInStock = p.UnitsInStock,
        UnitsOnOrder = p.UnitsOnOrder,
        ReorderLevel = p.ReorderLevel,
        Discontinued = p.Discontinued
    };

    public static Product ToEntity(this CreateProductRequest request) => new()
    {
        ProductName = request.Name.Trim(),
        CategoryId = request.CategoryId,
        QuantityPerUnit = request.QuantityPerUnit,
        UnitPrice = request.UnitPrice,
        UnitsInStock = request.UnitsInStock,
        UnitsOnOrder = request.UnitsOnOrder,
        ReorderLevel = request.ReorderLevel,
        Discontinued = request.Discontinued
    };

    // Copia los campos del PUT sobre la entidad que ya está cargada.
    public static void ApplyTo(this UpdateProductRequest request, Product product)
    {
        product.ProductName = request.Name.Trim();
        product.CategoryId = request.CategoryId;
        product.QuantityPerUnit = request.QuantityPerUnit;
        product.UnitPrice = request.UnitPrice;
        product.UnitsInStock = request.UnitsInStock;
        product.UnitsOnOrder = request.UnitsOnOrder;
        product.ReorderLevel = request.ReorderLevel;
        product.Discontinued = request.Discontinued;
    }

    public static ProductDetail ToDetail(this Product product) => new()
    {
        Id = product.ProductId,
        Name = product.ProductName,
        CategoryId = product.CategoryId,
        QuantityPerUnit = product.QuantityPerUnit,
        UnitPrice = product.UnitPrice,
        UnitsInStock = product.UnitsInStock,
        UnitsOnOrder = product.UnitsOnOrder,
        ReorderLevel = product.ReorderLevel,
        Discontinued = product.Discontinued,
        Category = product.Category.ToDetail()
    };
}
