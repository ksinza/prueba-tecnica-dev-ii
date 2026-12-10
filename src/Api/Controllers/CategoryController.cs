using Microsoft.AspNetCore.Mvc;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Api.Controllers;

[ApiController]
[Route("Category")]
public class CategoryController(ICategoryService categories) : ControllerBase
{
    // Existe para el formulario de productos y el filtro del listado. Sin paginación: son pocas categorías.
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryListItem>>> List() =>
        Ok(await categories.ListAsync());

    [HttpPost]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCategoryRequest request)
    {
        var created = await categories.CreateAsync(request);
        // 201 con el cuerpo; sin Location porque no hay GET /Category/{id} (el enunciado no lo pide).
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
