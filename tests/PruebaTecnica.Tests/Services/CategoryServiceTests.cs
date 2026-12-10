using Moq;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Services;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Tests.Services;

public class CategoryServiceTests
{
    private readonly Mock<ICategoryRepository> _repo = new();
    private readonly CategoryService _service;

    public CategoryServiceTests() => _service = new CategoryService(_repo.Object);

    [Fact]
    public async Task List_ReturnsWhatTheRepositoryProvides_WithoutTouchingOtherMethods()
    {
        var items = new List<CategoryListItem>
        {
            new() { Id = 2, Name = "CLOUD" },
            new() { Id = 1, Name = "SERVIDORES" }
        };
        _repo.Setup(r => r.ListAsync()).ReturnsAsync(items);

        var result = await _service.ListAsync();

        Assert.Equal(["CLOUD", "SERVIDORES"], result.Select(c => c.Name)); // el orden que da el repositorio se conserva
        Assert.Equal(2, result[0].Id);
        _repo.Verify(r => r.ListAsync(), Times.Once);
        _repo.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task List_WithNoCategories_ReturnsEmptyList()
    {
        _repo.Setup(r => r.ListAsync()).ReturnsAsync([]);

        Assert.Empty(await _service.ListAsync());
    }

    [Fact]
    public async Task Create_NewCategory_SavesAndReturnsResponse()
    {
        _repo.Setup(r => r.ExistsByNameAsync("SERVIDORES")).ReturnsAsync(false);
        _repo.Setup(r => r.AddAsync(It.IsAny<Category>()))
            .ReturnsAsync((Category c) => { c.CategoryId = 7; return c; });

        var result = await _service.CreateAsync(new CreateCategoryRequest { Name = "SERVIDORES", Description = "d" });

        Assert.Equal(7, result.Id);
        Assert.Equal("SERVIDORES", result.Name);
        Assert.Equal("d", result.Description);
    }

    [Fact]
    public async Task Create_TrimsNameBeforeCheckingDuplicates()
    {
        _repo.Setup(r => r.ExistsByNameAsync("CLOUD")).ReturnsAsync(false);
        _repo.Setup(r => r.AddAsync(It.IsAny<Category>())).ReturnsAsync((Category c) => c);

        var result = await _service.CreateAsync(new CreateCategoryRequest { Name = "  CLOUD  " });

        Assert.Equal("CLOUD", result.Name);
        _repo.Verify(r => r.ExistsByNameAsync("CLOUD"), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateName_ThrowsConflictAndDoesNotSave()
    {
        _repo.Setup(r => r.ExistsByNameAsync("CLOUD")).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.CreateAsync(new CreateCategoryRequest { Name = "CLOUD" }));

        _repo.Verify(r => r.AddAsync(It.IsAny<Category>()), Times.Never);
    }

    [Fact]
    public async Task Create_PictureBase64_IsDecodedToBytes()
    {
        Category? saved = null;
        _repo.Setup(r => r.AddAsync(It.IsAny<Category>()))
            .ReturnsAsync((Category c) => { saved = c; return c; });

        await _service.CreateAsync(new CreateCategoryRequest { Name = "CLOUD", PictureBase64 = Convert.ToBase64String(new byte[] { 1, 2, 3 }) });

        Assert.Equal(new byte[] { 1, 2, 3 }, saved!.Picture);
    }

    [Fact]
    public async Task Create_InvalidBase64_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.CreateAsync(new CreateCategoryRequest { Name = "CLOUD", PictureBase64 = "esto no es base64!!" }));

        _repo.Verify(r => r.AddAsync(It.IsAny<Category>()), Times.Never);
    }
}
