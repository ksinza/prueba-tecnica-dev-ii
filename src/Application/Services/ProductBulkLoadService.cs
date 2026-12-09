using System.Diagnostics;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Application.Services;

public class ProductBulkLoadService(ICategoryRepository categories, IProductBulkWriter writer) : IProductBulkLoadService
{
    public async Task<BulkLoadResponse> LoadAsync(int count, CancellationToken cancellationToken = default)
    {
        if (count is < BulkLoadLimits.MinCount or > BulkLoadLimits.MaxCount)
        {
            throw new ValidationException(
                $"count debe estar entre {BulkLoadLimits.MinCount} y {BulkLoadLimits.MaxCount}.");
        }

        var ids = await categories.GetIdsByNamesAsync([ProductGenerator.ServersCategory, ProductGenerator.CloudCategory]);

        var missing = new[] { ProductGenerator.ServersCategory, ProductGenerator.CloudCategory }
            .Where(name => !ids.ContainsKey(name))
            .ToList();
        if (missing.Count > 0)
        {
            var names = string.Join(" y ", missing.Select(n => $"'{n}'"));
            var message = missing.Count == 1
                ? $"Falta la categoría {names}. Créela con POST /Category antes de la carga masiva."
                : $"Faltan las categorías {names}. Créelas con POST /Category antes de la carga masiva.";
            throw new ValidationException(message);
        }

        var products = ProductGenerator.Generate(
            count,
            ids[ProductGenerator.ServersCategory],
            ids[ProductGenerator.CloudCategory],
            Random.Shared);

        var stopwatch = Stopwatch.StartNew();
        var inserted = await writer.WriteAsync(products, cancellationToken);
        stopwatch.Stop();

        return new BulkLoadResponse { Inserted = inserted, ElapsedMilliseconds = stopwatch.ElapsedMilliseconds };
    }
}
