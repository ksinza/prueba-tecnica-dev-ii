using Microsoft.AspNetCore.Mvc;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Api.Controllers;

[ApiController]
[Route("Products")]
public class ProductsController(IProductService products, IProductBulkLoadService bulkLoad) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductListItem>>> Search([FromQuery] ProductQuery query) =>
        await products.SearchAsync(query);

    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetail>> GetById(int id) =>
        await products.GetByIdAsync(id);

    // Carga masiva: genera productos aleatorios y los inserta todos juntos. El cuerpo es opcional
    // ({} o sin cuerpo = 100.000). 201 con el resumen; sin Location porque no crea un recurso consultable.
    [HttpPost("/Product")]
    [ProducesResponseType(typeof(BulkLoadResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BulkLoad(BulkLoadRequest? request, CancellationToken cancellationToken)
    {
        var result = await bulkLoad.LoadAsync(request?.Count ?? BulkLoadLimits.DefaultCount, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    // Ruta absoluta: el enunciado fija POST /Product para la carga masiva,
    // así que el alta de un solo producto vive en /Product/single.
    [HttpPost("/Product/single")]
    [ProducesResponseType(typeof(ProductDetail), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateProductRequest request)
    {
        var created = await products.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, UpdateProductRequest request)
    {
        await products.UpdateAsync(id, request);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        await products.DeleteAsync(id);
        return NoContent();
    }
}
