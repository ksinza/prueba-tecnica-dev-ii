using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Mappings;

namespace PruebaTecnica.Application.Services;

public class CategoryService(ICategoryRepository categories) : ICategoryService
{
    public async Task<CategoryResponse> CreateAsync(CreateCategoryRequest request)
    {
        var category = request.ToEntity(); // también valida el base64

        if (await categories.ExistsByNameAsync(category.CategoryName))
        {
            throw new ConflictException($"Ya existe una categoría llamada '{category.CategoryName}'.");
        }

        var saved = await categories.AddAsync(category);
        return saved.ToResponse();
    }

    public Task<IReadOnlyList<CategoryListItem>> ListAsync() => categories.ListAsync();
}
