using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Domain.Entities;
using PruebaTecnica.Infrastructure.Persistence.Repositories;

namespace PruebaTecnica.Tests.Integration;

// Dos peticiones simultáneas con el mismo nombre pueden pasar juntas la comprobación "¿ya existe?" y las dos intentan insertar:
// el índice único de MySQL rechaza a la segunda (error 1062) y el repositorio lo traduce a 409.
[Collection(IntegrationCollection.Name)]
public class CategoryRaceIntegrationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    // Prueba "natural": 10 peticiones lanzadas a la vez. Comprueba el resultado final, pero NO garantiza que la
    // carrera ocurra: con 10 peticiones las comprobaciones "¿ya existe?" suelen terminar tras el primer insert, y todos los
    // 409 salen de esa comprobación (se vio al sabotear: seguía pasando sin la conversión del error 1062).
    [Fact]
    public async Task CreateCategory_SameNameInParallel_OneCreated_TheRestConflict_OneRowInDatabase()
    {
        const int parallelRequests = 10;
        var client = await Fixture.CreateAuthenticatedClientAsync(); // el login (lento por el hash) queda fuera de la carrera

        // La "compuerta" hace que las 10 peticiones arranquen a la vez en lugar de una detrás de otra.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = Enumerable.Range(0, parallelRequests).Select(async _ =>
        {
            await gate.Task;
            return await client.PostAsJsonAsync("/Category", new CreateCategoryRequest { Name = "CARRERA" });
        }).ToList();
        gate.SetResult();
        var responses = await Task.WhenAll(requests);

        var statuses = responses.Select(r => (int)r.StatusCode).OrderBy(s => s).ToList();
        var summary = string.Join(", ", statuses);

        Assert.True(statuses.Count(s => s == 201) == 1, $"Debía haber exactamente un 201. Estados: {summary}");
        Assert.True(statuses.Count(s => s == 409) == parallelRequests - 1, $"El resto debía ser 409. Estados: {summary}");
        Assert.Equal(1, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Categories WHERE CategoryName = 'CARRERA'"));
    }

    // Prueba "forzada": la carrera ocurre SIEMPRE. Un decorador (solo de prueba) envuelve el repositorio REAL y, después de
    // comprobar "¿ya existe?", espera a que las 10 peticiones hayan hecho esa comprobación. Así las 10 ven "no existe" y las
    // 10 intentan insertar: una gana y las otras 9 chocan con el índice único (1062), que debe convertirse en 409.
    [Fact]
    public async Task CreateCategory_RaceForcedPastTheExistenceCheck_UniqueIndexRejectsTheLosersAs409()
    {
        const int parallelRequests = 10;
        var raceGate = new RaceGate(parallelRequests);
        await using var raceFactory = Fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICategoryRepository>();
            services.AddScoped<ICategoryRepository>(provider =>
                new RaceForcingCategoryRepository(ActivatorUtilities.CreateInstance<CategoryRepository>(provider), raceGate));
        }));
        var client = await Fixture.CreateAuthenticatedClientAsync(raceFactory);

        var responses = await Task.WhenAll(Enumerable.Range(0, parallelRequests)
            .Select(_ => client.PostAsJsonAsync("/Category", new CreateCategoryRequest { Name = "CARRERA" })));

        var statuses = responses.Select(r => (int)r.StatusCode).OrderBy(s => s).ToList();
        var summary = string.Join(", ", statuses);

        // La carrera se forzó de verdad: las 10 llegaron a la comprobación y NINGUNA vio la categoría ya creada.
        Assert.Equal(parallelRequests, raceGate.Arrived);
        Assert.Equal(0, raceGate.SawExisting);

        Assert.True(statuses.Count(s => s == 201) == 1, $"Debía haber exactamente un 201. Estados: {summary}");
        Assert.True(statuses.Count(s => s == 409) == parallelRequests - 1, $"Los 9 perdedores debían ser 409. Estados: {summary}");
        Assert.Equal(1, await Fixture.ScalarAsync("SELECT COUNT(*) FROM Categories WHERE CategoryName = 'CARRERA'"));
    }

    // Espera (sin bloquear hilos) a que lleguen todas las peticiones esperadas y lleva la cuenta de lo que vieron.
    private sealed class RaceGate(int expected)
    {
        private readonly TaskCompletionSource _everyoneArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;
        private int _sawExisting;

        public int Arrived => _arrived;

        public int SawExisting => _sawExisting;

        public async Task ArriveAsync(bool categoryAlreadyExisted)
        {
            if (categoryAlreadyExisted)
            {
                Interlocked.Increment(ref _sawExisting);
            }

            if (Interlocked.Increment(ref _arrived) == expected)
            {
                _everyoneArrived.SetResult();
            }

            // Si alguna petición no llega, la prueba falla con un mensaje claro en vez de quedarse colgada.
            var finished = await Task.WhenAny(_everyoneArrived.Task, Task.Delay(TimeSpan.FromSeconds(30)));
            if (finished != _everyoneArrived.Task)
            {
                throw new TimeoutException($"Solo llegaron {_arrived} de {expected} peticiones a la comprobación.");
            }
        }
    }

    // Todo delega en el repositorio real; lo único que cambia es la espera después de ExistsByNameAsync.
    private sealed class RaceForcingCategoryRepository(ICategoryRepository inner, RaceGate gate) : ICategoryRepository
    {
        public async Task<bool> ExistsByNameAsync(string name)
        {
            var exists = await inner.ExistsByNameAsync(name);
            await gate.ArriveAsync(exists);
            return exists;
        }

        public Task<bool> ExistsAsync(int categoryId) => inner.ExistsAsync(categoryId);

        public Task<Category> AddAsync(Category category) => inner.AddAsync(category);

        public Task<IReadOnlyDictionary<string, int>> GetIdsByNamesAsync(IEnumerable<string> names) => inner.GetIdsByNamesAsync(names);

        public Task<IReadOnlyList<CategoryListItem>> ListAsync() => inner.ListAsync();
    }
}
