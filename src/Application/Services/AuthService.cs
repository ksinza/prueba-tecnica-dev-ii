using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Application.Exceptions;
using PruebaTecnica.Application.Interfaces;

namespace PruebaTecnica.Application.Services;

public class AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens) : IAuthService
{
    // Un solo mensaje para "usuario inexistente" y "contraseña incorrecta": así la respuesta
    // no permite averiguar qué usuarios existen.
    private const string InvalidCredentials = "Usuario o contraseña incorrectos.";

    // Hash de relleno: tiene el formato y el costo reales (iteraciones.sal.hash, 600.000 iteraciones), pero se generó una vez a partir
    // de una contraseña aleatoria que nadie conoce. Cuando el usuario no existe se verifica la contraseña contra él para que esa
    // ruta tarde lo mismo que la de "contraseña incorrecta": sin esto, responder antes revelaría qué usuarios existen.
    private const string DummyPasswordHash = "600000.VBVpVfB7sGVG1+BE6hlY9g==.acSjJB8oPFqJYI/gSb0hqTVy7vD2zbRGZgsKbNxTJcI=";

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var user = await users.GetByUsernameAsync(request.Username);

        // Se verifica SIEMPRE, exista o no el usuario, y solo después se decide.
        var passwordMatches = hasher.Verify(request.Password, user?.PasswordHash ?? DummyPasswordHash);

        if (user is null || !passwordMatches)
        {
            throw new UnauthorizedException(InvalidCredentials);
        }

        return tokens.CreateToken(user.UserId, user.Username);
    }
}
