using Microsoft.AspNetCore.Mvc;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Api.Controllers;

[ApiController]
[Route("Category")]
public class CategoryController(ICategoryService categories) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCategoryRequest request)
    {
        var created = await categories.CreateAsync(request);
        // No hay GET /Category/{id} (el enunciado no lo pide); el Location indica el recurso creado.
        return Created($"/Category/{created.Id}", created);
    }
}
