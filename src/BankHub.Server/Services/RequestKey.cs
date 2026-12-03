using BankHub.Shared.Protocol;

namespace BankHub.Server.Services;

/// <summary>
/// Ключ идемпотентности клиентского запроса (расширение S17). Клиент создаёт ключ на одну попытку
/// перевода или платежа и повторяет запрос с тем же ключом после обрыва связи либо после ввода
/// одноразового кода. Сервер хранит ключ в операции и по уникальному индексу не создаёт вторую операцию.
/// </summary>
internal static class RequestKey
{
    /// <summary>Максимальная длина ключа; совпадает с ограничением столбца <c>Transactions.RequestKey</c>.</summary>
    public const int MaxLength = 64;

    /// <summary>Проверяет ключ и возвращает его без пробелов; пустой ключ означает обычный запрос без защиты от повтора.</summary>
    public static string? Normalize(string? value)
    {
        var key = value?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        if (key.Length > MaxLength || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new ApiException(ErrorCodes.Validation,
                $"Ключ запроса: до {MaxLength} символов (латинские буквы, цифры, дефис и подчёркивание)");
        }

        return key;
    }
}
