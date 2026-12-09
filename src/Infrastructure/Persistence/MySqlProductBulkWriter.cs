using System.Data;
using MySqlConnector;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence;

// Carga masiva con MySqlBulkCopy (LOAD DATA LOCAL INFILE por debajo). Requiere local_infile
// activo en el servidor y AllowLoadLocalInfile=true en la cadena de conexión.
public class MySqlProductBulkWriter(string connectionString) : IProductBulkWriter
{
    // Filas por lote: acota la memoria (un lote en un DataTable, no los 100.000 ni el millón).
    private const int BatchSize = 50_000;

    public async Task<int> WriteAsync(IEnumerable<Product> products, CancellationToken cancellationToken = default)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        // Una sola transacción para todos los lotes: si algo falla, el Dispose hace rollback
        // y no queda una carga a medias.
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var inserted = 0;
        foreach (var batch in products.Chunk(BatchSize))
        {
            var bulkCopy = new MySqlBulkCopy(connection, transaction) { DestinationTableName = "Products" };

            // ProductId (autoincremental) no se envía: se mapea solo cada columna del DataTable.
            var table = ToDataTable(batch);
            for (var i = 0; i < table.Columns.Count; i++)
            {
                bulkCopy.ColumnMappings.Add(new MySqlBulkCopyColumnMapping(i, table.Columns[i].ColumnName));
            }

            var result = await bulkCopy.WriteToServerAsync(table, cancellationToken);
            inserted += result.RowsInserted;
        }

        await transaction.CommitAsync(cancellationToken);
        return inserted;
    }

    private static DataTable ToDataTable(Product[] products)
    {
        var table = new DataTable();
        table.Columns.Add("ProductName", typeof(string));
        table.Columns.Add("CategoryId", typeof(int));
        table.Columns.Add("QuantityPerUnit", typeof(string));
        table.Columns.Add("UnitPrice", typeof(decimal));
        table.Columns.Add("UnitsInStock", typeof(int));
        table.Columns.Add("UnitsOnOrder", typeof(int));
        table.Columns.Add("ReorderLevel", typeof(int));
        table.Columns.Add("Discontinued", typeof(bool));

        foreach (var p in products)
        {
            table.Rows.Add(p.ProductName, p.CategoryId, p.QuantityPerUnit, p.UnitPrice,
                p.UnitsInStock, p.UnitsOnOrder, p.ReorderLevel, p.Discontinued);
        }

        return table;
    }
}
