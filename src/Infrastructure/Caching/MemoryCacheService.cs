using Microsoft.Extensions.Caching.Memory;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Infrastructure.Caching;

// Caché en memoria del proceso: cada instancia de la API tiene la suya (ver "Escalado horizontal" en el README).
public class MemoryCacheService(IMemoryCache cache) : ICacheService
{
    public async Task<T?> GetOrCreateAsync<T>(string key, Func<Task<T?>> factory, TimeSpan ttl) where T : class
    {
        if (cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        // Limitación aceptada, sin bloqueos: si dos peticiones fallan en la caché a la vez,
        // las dos ejecutan la fábrica y la última en terminar deja su valor. Es solo trabajo repetido.
        var value = await factory();

        if (value is not null)
        {
            cache.Set(key, value, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ttl, // vence a los ttl de guardarse, aunque se lea seguido
                Size = 1                               // cada entrada cuenta 1 contra el SizeLimit
            });
        }

        return value;
    }

    public Task RemoveAsync(string key)
    {
        cache.Remove(key);
        return Task.CompletedTask;
    }
}
