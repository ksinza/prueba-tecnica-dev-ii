using Microsoft.Extensions.Caching.Memory;
using PruebaTecnica.Infrastructure.Caching;

namespace PruebaTecnica.Tests.Caching;

// Pruebas de la implementación real sobre IMemoryCache (sin mocks).
public class MemoryCacheServiceTests
{
    private static readonly TimeSpan LongTtl = TimeSpan.FromMinutes(5);

    private sealed class Item(string value)
    {
        public string Value { get; } = value;
    }

    private static MemoryCache NewCache(long sizeLimit = 100) => new(new MemoryCacheOptions { SizeLimit = sizeLimit });

    [Fact]
    public async Task GetOrCreate_Miss_RunsFactoryAndReturnsTheValue()
    {
        var service = new MemoryCacheService(NewCache());

        var result = await service.GetOrCreateAsync("k", () => Task.FromResult<Item?>(new Item("a")), LongTtl);

        Assert.Equal("a", result!.Value);
    }

    [Fact]
    public async Task GetOrCreate_Hit_ReturnsTheStoredValueWithoutRunningTheFactory()
    {
        var service = new MemoryCacheService(NewCache());
        var calls = 0;
        Task<Item?> Factory() { calls++; return Task.FromResult<Item?>(new Item("a")); }

        var first = await service.GetOrCreateAsync("k", Factory, LongTtl);
        var second = await service.GetOrCreateAsync("k", Factory, LongTtl);

        Assert.Same(first, second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrCreate_FactoryReturnsNull_StoresNothing()
    {
        var cache = NewCache();
        var service = new MemoryCacheService(cache);
        var calls = 0;
        Task<Item?> Factory() { calls++; return Task.FromResult<Item?>(null); }

        Assert.Null(await service.GetOrCreateAsync("k", Factory, LongTtl));
        Assert.Null(await service.GetOrCreateAsync("k", Factory, LongTtl));

        Assert.Equal(2, calls);      // se volvió a ejecutar la fábrica
        Assert.Equal(0, cache.Count); // y nada quedó guardado
    }

    [Fact]
    public async Task Remove_DeletesTheKey_SoTheNextReadRunsTheFactoryAgain()
    {
        var service = new MemoryCacheService(NewCache());
        var calls = 0;
        Task<Item?> Factory() { calls++; return Task.FromResult<Item?>(new Item("a")); }

        await service.GetOrCreateAsync("k", Factory, LongTtl);
        await service.RemoveAsync("k");
        await service.GetOrCreateAsync("k", Factory, LongTtl);

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Remove_OnlyAffectsThatKey()
    {
        var service = new MemoryCacheService(NewCache());
        var other = await service.GetOrCreateAsync("otra", () => Task.FromResult<Item?>(new Item("x")), LongTtl);

        await service.RemoveAsync("k");

        var again = await service.GetOrCreateAsync("otra", () => Task.FromResult<Item?>(new Item("distinto")), LongTtl);
        Assert.Same(other, again);
    }

    [Fact]
    public async Task GetOrCreate_RespectsTheSizeLimit_NeverStoresMoreEntriesThanTheLimit()
    {
        var cache = NewCache(sizeLimit: 3);
        var service = new MemoryCacheService(cache);

        for (var i = 0; i < 10; i++)
        {
            var key = $"k{i}";
            await service.GetOrCreateAsync(key, () => Task.FromResult<Item?>(new Item(key)), LongTtl);
        }

        Assert.True(cache.Count <= 3, $"Había {cache.Count} entradas con un límite de 3");
    }

    // Solo se comprueba el vencimiento (esperar de más nunca lo rompe); "sigue vivo dentro del ttl"
    // ya lo cubre la prueba del acierto con un ttl largo, sin depender de cuánto tarde el equipo.
    [Fact]
    public async Task GetOrCreate_ExpiresAfterTheTtl()
    {
        var service = new MemoryCacheService(NewCache());
        var calls = 0;
        Task<Item?> Factory() { calls++; return Task.FromResult<Item?>(new Item("a")); }
        var ttl = TimeSpan.FromMilliseconds(30);

        await service.GetOrCreateAsync("k", Factory, ttl);
        await Task.Delay(ttl + TimeSpan.FromMilliseconds(120)); // lo mínimo razonable para pasar el vencimiento
        await service.GetOrCreateAsync("k", Factory, ttl);

        Assert.Equal(2, calls); // venció: se volvió a ejecutar la fábrica
    }
}
