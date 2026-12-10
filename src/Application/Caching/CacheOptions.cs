namespace PruebaTecnica.Application.Caching;

// Configuración de la caché (sección "Cache" de appsettings.json). Valores por defecto: 5 minutos y 10.000 entradas.
public class CacheOptions
{
    public int ProductDetailTtlMinutes { get; set; } = 5;

    // Máximo de entradas en memoria: sin tope, 100.000+ productos consultados llenarían la memoria.
    public int MaxEntries { get; set; } = 10_000;

    public TimeSpan ProductDetailTtl => TimeSpan.FromMinutes(ProductDetailTtlMinutes);
}

public static class CacheKeys
{
    public static string Product(int id) => $"product:{id}";
}
