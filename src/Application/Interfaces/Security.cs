using PruebaTecnica.Application.Dtos;
using PruebaTecnica.Domain.Entities;

namespace PruebaTecnica.Application.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string storedHash);
}

public interface ITokenService
{
    LoginResponse CreateToken(int userId, string username);
}

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username);
}

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request);
}
