using Moq;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Services;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Tests.Services;

public class ProductBulkLoadServiceTests
{
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<IProductBulkWriter> _writer = new();
    private readonly ProductBulkLoadService _service;

    public ProductBulkLoadServiceTests() => _service = new ProductBulkLoadService(_categories.Object, _writer.Object);

    private void SetupCategories(params (string Name, int Id)[] existing) =>
        _categories.Setup(c => c.GetIdsByNamesAsync(It.IsAny<IEnumerable<string>>()))
            .ReturnsAsync(existing.ToDictionary(e => e.Name, e => e.Id, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public async Task Load_BothCategoriesExist_WritesExactCountWithOnlyThoseCategories()
    {
        SetupCategories(("SERVIDORES", 1), ("CLOUD", 2));
        List<Product>? written = null;
        _writer.Setup(w => w.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<Product> products, CancellationToken _) =>
            {
                written = products.ToList(); // el writer real consume la secuencia
                return Task.FromResult(written.Count);
            });

        var result = await _service.LoadAsync(1234);

        Assert.Equal(1234, result.Inserted);
        Assert.Equal(1234, written!.Count);
        Assert.All(written, p => Assert.Contains(p.CategoryId, new[] { 1, 2 }));
    }

    [Fact]
    public async Task Load_ReportsWhatTheWriterInserted_AndElapsedTime()
    {
        SetupCategories(("SERVIDORES", 1), ("CLOUD", 2));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(99);

        var result = await _service.LoadAsync(100);

        Assert.Equal(99, result.Inserted);
        Assert.True(result.ElapsedMilliseconds >= 0);
    }

    [Theory]
    [InlineData("SERVIDORES", "CLOUD")]
    [InlineData("CLOUD", "SERVIDORES")]
    public async Task Load_OneCategoryMissing_ThrowsValidationNamingIt(string existing, string missing)
    {
        SetupCategories((existing, 1));

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _service.LoadAsync(10));

        Assert.Contains($"'{missing}'", ex.Message);
        Assert.DoesNotContain($"'{existing}'", ex.Message);
        Assert.StartsWith("Falta la categoría", ex.Message); // singular cuando falta una
        Assert.Contains("POST /Category", ex.Message);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Load_BothMissing_NamesBoth()
    {
        SetupCategories();

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _service.LoadAsync(10));

        Assert.Contains("Faltan las categorías 'SERVIDORES' y 'CLOUD'", ex.Message);
        Assert.Contains("Créelas con POST /Category", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(BulkLoadLimits.MaxCount + 1)]
    public async Task Load_CountOutOfRange_ThrowsValidationWithoutTouchingTheDatabase(int count)
    {
        await Assert.ThrowsAsync<ValidationException>(() => _service.LoadAsync(count));

        _categories.Verify(c => c.GetIdsByNamesAsync(It.IsAny<IEnumerable<string>>()), Times.Never);
        _writer.Verify(w => w.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(BulkLoadLimits.MinCount)]
    [InlineData(BulkLoadLimits.MaxCount)]
    public async Task Load_CountAtTheLimits_IsAccepted(int count)
    {
        SetupCategories(("SERVIDORES", 1), ("CLOUD", 2));
        _writer.Setup(w => w.WriteAsync(It.IsAny<IEnumerable<Product>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(count); // no se enumera: el millón solo se declara, no se genera

        var result = await _service.LoadAsync(count);

        Assert.Equal(count, result.Inserted);
    }
}
