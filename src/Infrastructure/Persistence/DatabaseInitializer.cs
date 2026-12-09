using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    // Se llama una vez al arrancar la API: deja la base creada, con el esquema al día y el usuario semilla.
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();
        await SeedUserAsync(scope.ServiceProvider, db);
    }

    // El usuario semilla NO va en la migración: sus credenciales vienen de Seed__Username y
    // Seed__Password (variables de entorno), así que nada secreto queda en el repositorio.
    private static async Task SeedUserAsync(IServiceProvider services, AppDbContext db)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));

        var username = configuration["Seed:Username"];
        var password = configuration["Seed:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed__Username o Seed__Password no están definidos: no se crea el usuario semilla y no habrá con quién iniciar sesión.");
            return;
        }

        if (await db.Users.AnyAsync(u => u.Username == username))
        {
            return; // ya existe: no se toca (ni se cambia su contraseña)
        }

        var hasher = services.GetRequiredService<IPasswordHasher>();
        db.Users.Add(new User { Username = username, PasswordHash = hasher.Hash(password) });
        await db.SaveChangesAsync();
        logger.LogInformation("Usuario semilla '{Username}' creado.", username);
    }
}
