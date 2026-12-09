using PruebaTecnica.Infrastructure.Security;

namespace PruebaTecnica.Tests.Security;

public class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_SamePasswordTwice_ProducesDifferentHashesBecauseOfSalt()
    {
        var first = _hasher.Hash("misma-clave");
        var second = _hasher.Hash("misma-clave");

        Assert.NotEqual(first, second);
        Assert.True(_hasher.Verify("misma-clave", first));
        Assert.True(_hasher.Verify("misma-clave", second));
    }

    [Fact]
    public void Hash_HasIterationsSaltHashFormat()
    {
        var parts = _hasher.Hash("clave").Split('.');

        Assert.Equal(3, parts.Length);
        Assert.True(int.Parse(parts[0]) >= 100_000);
        Assert.Equal(16, Convert.FromBase64String(parts[1]).Length);
        Assert.Equal(32, Convert.FromBase64String(parts[2]).Length);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("correcta");

        Assert.True(_hasher.Verify("correcta", hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = _hasher.Hash("correcta");

        Assert.False(_hasher.Verify("incorrecta", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-un-hash")]
    [InlineData("abc.def.ghi")]
    [InlineData("600000.%%%.%%%")]
    public void Verify_MalformedStoredHash_ReturnsFalseWithoutThrowing(string stored)
    {
        Assert.False(_hasher.Verify("lo-que-sea", stored));
    }
}
