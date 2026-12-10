using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PruebaTecnica.Application.Caching;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Infrastructure.Caching;
using PruebaTecnica.Infrastructure.Persistence;
using PruebaTecnica.Infrastructure.Persistence.Repositories;
using PruebaTecnica.Infrastructure.Security;

namespace PruebaTecnica.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Falta la cadena de conexión. Defina la variable de entorno ConnectionStrings__Default.");

        // Versión del servidor fija: así no hace falta conectarse a la base para construir el contexto
        // (por ejemplo al generar migraciones).
        services.AddDbContext<AppDbContext>(options =>
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0))));

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IProductBulkWriter>(_ => new MySqlProductBulkWriter(connectionString));

        // Seguridad: JwtOptions se valida aquí, así la API no arranca con una clave ausente o corta.
        services.AddSingleton(JwtOptions.FromConfiguration(configuration));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();

        // Caché: TTL y tope de entradas salen de la sección "Cache" (con valores por defecto).
        var cacheOptions = ReadCacheOptions(configuration);
        services.AddSingleton(cacheOptions);
        services.AddMemoryCache(options => options.SizeLimit = cacheOptions.MaxEntries);
        services.AddSingleton<ICacheService, MemoryCacheService>();

        return services;
    }

    private static CacheOptions ReadCacheOptions(IConfiguration configuration)
    {
        var options = new CacheOptions();

        if (int.TryParse(configuration["Cache:ProductDetailTtlMinutes"], out var ttl))
        {
            options.ProductDetailTtlMinutes = ttl;
        }
        if (int.TryParse(configuration["Cache:MaxEntries"], out var maxEntries))
        {
            options.MaxEntries = maxEntries;
        }

        if (options.ProductDetailTtlMinutes <= 0 || options.MaxEntries <= 0)
        {
            throw new InvalidOperationException("Cache:ProductDetailTtlMinutes y Cache:MaxEntries deben ser mayores que cero.");
        }

        return options;
    }
}
