using System.Security.Cryptography;
using CustomerImport.Application.Abstractions.Security;

namespace CustomerImport.Infrastructure.Security;

/// <summary>
/// PBKDF2 (HMAC-SHA256, 100.000 tekrar, 16 bayt tuz) ile parola özeti.
/// Biçim: <c>PBKDF2-SHA256${tekrar}${tuz-base64}${özet-base64}</c>
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    public const string Prefix = "PBKDF2-SHA256";
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    // Bilinmeyen kullanıcılarda da aynı sürede yanıt vermek için kullanılan sahte özet.
    private static readonly string DummyHash = new Pbkdf2PasswordHasher().Hash(Guid.NewGuid().ToString());

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        if (password is null) return false;
        if (string.IsNullOrEmpty(passwordHash)) passwordHash = DummyHash;

        var parts = passwordHash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out var iterations) || iterations <= 0)
            return false;

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected) && !ReferenceEquals(passwordHash, DummyHash);
    }
}
