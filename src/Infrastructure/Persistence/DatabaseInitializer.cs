using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PruebaTecnica.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    // Se llama una vez al arrancar la API: deja la base creada y con el esquema al día.
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();

        // Bloque 5: aquí se crea el usuario semilla si no existe (usuario y contraseña
        // desde configuración / variables de entorno, hash con la implementación de Infrastructure).
        // Los datos semilla NO van en la migración.
    }
}
