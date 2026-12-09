using PruebaTecnica.Application.Services;

namespace PruebaTecnica.Tests.Services;

public class ProductGeneratorTests
{
    private const int ServersId = 10;
    private const int CloudId = 20;

    private static List<Domain.Entities.Product> Generate(int count, int seed = 1) =>
        ProductGenerator.Generate(count, ServersId, CloudId, new Random(seed)).ToList();

    [Theory]
    [InlineData(1)]
    [InlineData(37)]
    [InlineData(5000)]
    public void Generate_ReturnsExactCount(int count)
    {
        Assert.Equal(count, Generate(count).Count);
    }

    [Fact]
    public void Generate_UsesOnlyTheTwoCategories_AndBothAppear()
    {
        var products = Generate(2000);

        Assert.All(products, p => Assert.Contains(p.CategoryId, new[] { ServersId, CloudId }));
        Assert.Contains(products, p => p.CategoryId == ServersId);
        Assert.Contains(products, p => p.CategoryId == CloudId);
    }

    [Fact]
    public void Generate_NamesMatchTheirCategory()
    {
        var products = Generate(2000);

        Assert.All(products.Where(p => p.CategoryId == ServersId), p => Assert.StartsWith("Servidor ", p.ProductName));
        Assert.All(products.Where(p => p.CategoryId == CloudId), p => Assert.StartsWith("Plan Cloud ", p.ProductName));
        Assert.All(products, p => Assert.InRange(p.ProductName.Length, 1, 100)); // cabe en la columna
    }

    [Fact]
    public void Generate_ValuesAreWithinRange()
    {
        var products = Generate(5000);

        Assert.All(products, p =>
        {
            Assert.InRange(p.UnitPrice, 10m, 10000m);
            Assert.Equal(p.UnitPrice, decimal.Round(p.UnitPrice, 2)); // dos decimales
            Assert.InRange(p.UnitsInStock, 0, 500);
            Assert.InRange(p.UnitsOnOrder, 0, 100);
            Assert.InRange(p.ReorderLevel, 0, 50);
            Assert.Equal("1 unidad", p.QuantityPerUnit);
        });
    }

    [Fact]
    public void Generate_AboutTenPercentAreDiscontinued()
    {
        var products = Generate(20000);

        var ratio = products.Count(p => p.Discontinued) / (double)products.Count;
        Assert.InRange(ratio, 0.08, 0.12);
    }

    [Fact]
    public void Generate_IsLazy_NothingIsCreatedUntilEnumerated()
    {
        var sequence = ProductGenerator.Generate(1_000_000_000, ServersId, CloudId, new Random(1));

        // Pedir solo 3 de mil millones debe ser inmediato y no agotar la memoria.
        Assert.Equal(3, sequence.Take(3).Count());
    }
}
