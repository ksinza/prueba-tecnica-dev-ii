using System.ComponentModel.DataAnnotations;

namespace PruebaTecnica.Application.Dtos;

public class CreateCategoryRequest
{
    [Required, MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    // Imagen en base64 (opcional). Se guarda como bytes en la base.
    public string? PictureBase64 { get; set; }
}

public class CategoryResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

// Elemento de la lista GET /Category: solo lo necesario para llenar un select (sin foto ni descripción).
public class CategoryListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

// Categoría tal como aparece dentro del detalle de un producto.
public class CategoryDetail
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? PictureBase64 { get; set; }
}
