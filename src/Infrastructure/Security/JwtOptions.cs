using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace PruebaTecnica.Infrastructure.Security;

public class JwtOptions
{
    public const int MinKeyLength = 32;

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;

    // Lee la sección "Jwt" y falla al arrancar, con un mensaje claro, si la configuración no sirve.
    // La clave no está en appsettings: viene de la variable de entorno Jwt__Key.
    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        var options = new JwtOptions
        {
            Issuer = configuration["Jwt:Issuer"] ?? string.Empty,
            Audience = configuration["Jwt:Audience"] ?? string.Empty,
            Key = configuration["Jwt:Key"] ?? string.Empty
        };

        // Si no viene o no es un número, se usa el valor por defecto (60).
        if (int.TryParse(configuration["Jwt:ExpiryMinutes"], out var minutes))
        {
            options.ExpiryMinutes = minutes;
        }

        if (string.IsNullOrWhiteSpace(options.Key))
        {
            throw new InvalidOperationException(
                $"Falta la clave JWT. Defina la variable de entorno Jwt__Key (mínimo {MinKeyLength} caracteres).");
        }
        if (options.Key.Length < MinKeyLength)
        {
            throw new InvalidOperationException(
                $"La clave JWT es demasiado corta ({options.Key.Length} caracteres). Jwt__Key debe tener al menos {MinKeyLength}.");
        }
        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
        {
            throw new InvalidOperationException("Falta Jwt:Issuer o Jwt:Audience en la configuración.");
        }
        if (options.ExpiryMinutes <= 0)
        {
            throw new InvalidOperationException("Jwt:ExpiryMinutes debe ser mayor que cero.");
        }

        return options;
    }

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(Key));
}
