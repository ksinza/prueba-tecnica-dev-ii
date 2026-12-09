using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Mappings;

public static class CategoryMappings
{
    public static Category ToEntity(this CreateCategoryRequest request) => new()
    {
        CategoryName = request.Name.Trim(),
        Description = request.Description,
        Picture = DecodePicture(request.PictureBase64)
    };

    public static CategoryResponse ToResponse(this Category category) => new()
    {
        Id = category.CategoryId,
        Name = category.CategoryName,
        Description = category.Description
    };

    public static CategoryDetail ToDetail(this Category category) => new()
    {
        Id = category.CategoryId,
        Name = category.CategoryName,
        Description = category.Description,
        PictureBase64 = category.Picture is null ? null : Convert.ToBase64String(category.Picture)
    };

    private static byte[]? DecodePicture(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
        {
            return null;
        }

        var buffer = new byte[base64.Length];
        if (!Convert.TryFromBase64String(base64, buffer, out var written))
        {
            throw new ValidationException("PictureBase64 no es una cadena base64 válida.");
        }

        return buffer[..written];
    }
}
