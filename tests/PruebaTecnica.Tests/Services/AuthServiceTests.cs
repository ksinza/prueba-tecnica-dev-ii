using Moq;
using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;
using PruebaTecnica.Application.Services;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly AuthService _service;

    public AuthServiceTests() => _service = new AuthService(_users.Object, _hasher.Object, _tokens.Object);

    private static LoginRequest Request(string user = "admin", string pwd = "secreto") =>
        new() { Username = user, Password = pwd };

    [Fact]
    public async Task Login_ValidCredentials_ReturnsToken()
    {
        var user = new User { UserId = 3, Username = "admin", PasswordHash = "hash" };
        var expected = new LoginResponse { Token = "jwt", ExpiresAt = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        _users.Setup(u => u.GetByUsernameAsync("admin")).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify("secreto", "hash")).Returns(true);
        _tokens.Setup(t => t.CreateToken(3, "admin")).Returns(expected);

        var result = await _service.LoginAsync(Request());

        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsUnauthorizedAndIssuesNoToken()
    {
        _users.Setup(u => u.GetByUsernameAsync("admin")).ReturnsAsync(new User { UserId = 3, Username = "admin", PasswordHash = "hash" });
        _hasher.Setup(h => h.Verify("mala", "hash")).Returns(false);

        await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(pwd: "mala")));

        _tokens.Verify(t => t.CreateToken(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Login_UnknownUser_ThrowsUnauthorizedAndIssuesNoToken()
    {
        _users.Setup(u => u.GetByUsernameAsync("nadie")).ReturnsAsync((User?)null);

        await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(user: "nadie")));

        _tokens.Verify(t => t.CreateToken(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Login_UnknownUserAndWrongPassword_ProduceTheSameMessage()
    {
        _users.Setup(u => u.GetByUsernameAsync("admin")).ReturnsAsync(new User { UserId = 3, Username = "admin", PasswordHash = "hash" });
        _users.Setup(u => u.GetByUsernameAsync("nadie")).ReturnsAsync((User?)null);
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), "hash")).Returns(false);

        var wrongPassword = await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(pwd: "mala")));
        var unknownUser = await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(user: "nadie")));

        Assert.Equal(wrongPassword.Message, unknownUser.Message);
    }

    // No se mide el tiempo (sería frágil en CI): se comprueba la causa, que con usuario inexistente también se calcule un hash.
    [Fact]
    public async Task Login_UnknownUser_StillVerifiesThePasswordAgainstAFillerHash_AndThrowsTheSameException()
    {
        _users.Setup(u => u.GetByUsernameAsync("admin")).ReturnsAsync(new User { UserId = 3, Username = "admin", PasswordHash = "hash" });
        _users.Setup(u => u.GetByUsernameAsync("nadie")).ReturnsAsync((User?)null);
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);

        var wrongPassword = await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(pwd: "mala")));
        _hasher.Invocations.Clear();
        var unknownUser = await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(user: "nadie", pwd: "cualquiera")));

        // Verify se llamó una vez, con la contraseña recibida y con un hash que no es el de ningún usuario ni está vacío...
        var call = Assert.Single(_hasher.Invocations);
        Assert.Equal("cualquiera", call.Arguments[0]);
        var filler = Assert.IsType<string>(call.Arguments[1]);
        Assert.NotEqual("hash", filler);
        // ...con el mismo formato y costo que los reales: iteraciones.sal.hash con 600.000 iteraciones.
        var parts = filler.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.Equal("600000", parts[0]);
        // Misma excepción y mismo mensaje que con contraseña incorrecta.
        Assert.IsType<UnauthorizedException>(unknownUser);
        Assert.Equal(wrongPassword.Message, unknownUser.Message);
        _tokens.Verify(t => t.CreateToken(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Login_UnknownUser_NeverIssuesATokenEvenIfTheFillerHashVerified()
    {
        _users.Setup(u => u.GetByUsernameAsync("nadie")).ReturnsAsync((User?)null);
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(true);

        await Assert.ThrowsAsync<UnauthorizedException>(() => _service.LoginAsync(Request(user: "nadie")));

        _tokens.Verify(t => t.CreateToken(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }
}
