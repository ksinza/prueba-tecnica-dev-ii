using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Application.Services;

public class AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens) : IAuthService
{
    // Un solo mensaje para "usuario inexistente" y "contraseña incorrecta": así la respuesta
    // no permite averiguar qué usuarios existen.
    private const string InvalidCredentials = "Usuario o contraseña incorrectos.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var user = await users.GetByUsernameAsync(request.Username);

        if (user is null || !hasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException(InvalidCredentials);
        }

        return tokens.CreateToken(user.UserId, user.Username);
    }
}
