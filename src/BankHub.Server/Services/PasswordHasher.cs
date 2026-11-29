using System.Security.Cryptography;

namespace BankHub.Server.Services;

/// <summary>
/// Хеширование паролей: PBKDF2-HMAC-SHA256, 100 000 итераций, соль 16 байт, хеш 32 байта.
/// Формат хранения: <c>v1.&lt;iterations&gt;.&lt;saltBase64&gt;.&lt;hashBase64&gt;</c>.
/// </summary>
public static class PasswordHasher
{
    private const string Version = "v1";
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int MaxIterations = 10_000_000;

    /// <summary>Возвращает строку хеша для сохранения в БД.</summary>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Version}.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    /// <summary>Проверяет пароль по сохранённому хешу (сравнение за постоянное время).</summary>
    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 4 || parts[0] != Version)
        {
            return false;
        }

        if (!int.TryParse(parts[1], out var iterations) || iterations < 1 || iterations > MaxIterations)
        {
            return false;
        }

        if (!TryDecode(parts[2], out var salt) || !TryDecode(parts[3], out var expected))
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static bool TryDecode(string text, out byte[] bytes)
    {
        var buffer = new byte[text.Length];
        if (Convert.TryFromBase64String(text, buffer, out var written) && written > 0)
        {
            bytes = buffer[..written];
            return true;
        }

        bytes = [];
        return false;
    }
}
