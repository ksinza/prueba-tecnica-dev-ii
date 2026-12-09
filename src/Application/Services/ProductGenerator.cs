using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Services;

// Arma productos aleatorios plausibles. No toca la base: solo produce entidades.
public static class ProductGenerator
{
    public const string ServersCategory = "SERVIDORES";
    public const string CloudCategory = "CLOUD";

    private static readonly string[] Brands = ["Dell", "HP", "Lenovo", "Supermicro", "Cisco", "IBM", "Fujitsu"];
    private static readonly string[] Models = ["R750", "DL380", "SR650", "SYS-2029", "UCS-C240", "x3650", "RX2540", "R650", "DL360"];
    private static readonly string[] CloudTiers = ["Básico", "Estándar", "Premium", "Empresarial", "Avanzado"];
    private static readonly int[] VCpus = [1, 2, 4, 8, 16, 32];

    // Secuencia perezosa: cada producto se crea cuando el consumidor lo pide.
    public static IEnumerable<Product> Generate(int count, int serversCategoryId, int cloudCategoryId, Random random)
    {
        for (var i = 0; i < count; i++)
        {
            var isServer = random.Next(2) == 0;

            yield return new Product
            {
                ProductName = isServer
                    ? $"Servidor {Pick(Brands, random)} {Pick(Models, random)}"
                    : $"Plan Cloud {Pick(CloudTiers, random)} {Pick(VCpus, random)} vCPU",
                CategoryId = isServer ? serversCategoryId : cloudCategoryId,
                QuantityPerUnit = "1 unidad",
                UnitPrice = random.Next(1_000, 1_000_001) / 100m, // 10,00 a 10000,00 con dos decimales
                UnitsInStock = random.Next(0, 501),
                UnitsOnOrder = random.Next(0, 101),
                ReorderLevel = random.Next(0, 51),
                Discontinued = random.NextDouble() < 0.10
            };
        }
    }

    private static T Pick<T>(T[] values, Random random) => values[random.Next(values.Length)];
}
