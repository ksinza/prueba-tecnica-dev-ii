using System.ComponentModel.DataAnnotations;

namespace PruebaTecnica.Application.Dtos;

public class CreateProductRequest
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [MaxLength(50)]
    public string? QuantityPerUnit { get; set; }

    [Range(0.0, 99999999.99)]
    public decimal UnitPrice { get; set; }

    [Range(0, int.MaxValue)]
    public int UnitsInStock { get; set; }

    [Range(0, int.MaxValue)]
    public int UnitsOnOrder { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; }

    public bool Discontinued { get; set; }
}

// Mismos campos que la creación, pero es un DTO aparte: pueden evolucionar por separado.
public class UpdateProductRequest
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [MaxLength(50)]
    public string? QuantityPerUnit { get; set; }

    [Range(0.0, 99999999.99)]
    public decimal UnitPrice { get; set; }

    [Range(0, int.MaxValue)]
    public int UnitsInStock { get; set; }

    [Range(0, int.MaxValue)]
    public int UnitsOnOrder { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; }

    public bool Discontinued { get; set; }
}

// Fila del listado. Incluye el nombre de la categoría para mostrarlo sin consultas extra.
public class ProductListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? QuantityPerUnit { get; set; }
    public decimal UnitPrice { get; set; }
    public int UnitsInStock { get; set; }
    public int UnitsOnOrder { get; set; }
    public int ReorderLevel { get; set; }
    public bool Discontinued { get; set; }
}

public class ProductDetail
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string? QuantityPerUnit { get; set; }
    public decimal UnitPrice { get; set; }
    public int UnitsInStock { get; set; }
    public int UnitsOnOrder { get; set; }
    public int ReorderLevel { get; set; }
    public bool Discontinued { get; set; }
    public CategoryDetail Category { get; set; } = new();
}

// Parámetros de GET /Products (vienen de la query string).
public class ProductQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    [MaxLength(100)]
    public string? Search { get; set; }

    public int? CategoryId { get; set; }

    [Range(0.0, 99999999.99)]
    public decimal? MinPrice { get; set; }

    [Range(0.0, 99999999.99)]
    public decimal? MaxPrice { get; set; }

    public bool? Discontinued { get; set; }
}

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}

// Cuerpo de POST /Product (carga masiva). El rango de Count lo valida el servicio.
public class BulkLoadRequest
{
    public int Count { get; set; } = BulkLoadLimits.DefaultCount;
}

public class BulkLoadResponse
{
    public int Inserted { get; set; }
    public long ElapsedMilliseconds { get; set; }
}

public static class BulkLoadLimits
{
    public const int DefaultCount = 100_000;
    public const int MinCount = 1;
    public const int MaxCount = 1_000_000;
}
