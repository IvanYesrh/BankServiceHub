namespace BankHub.Shared.Protocol;

/// <summary>Бизнес-ошибка протокола: код из <see cref="ErrorCodes"/> и сообщение на русском.</summary>
public sealed class ApiException : Exception
{
    /// <summary>Код ошибки (значение из <see cref="ErrorCodes"/>).</summary>
    public string Code { get; }

    /// <summary>Создаёт исключение с кодом ошибки и сообщением для пользователя.</summary>
    public ApiException(string code, string message) : base(message)
    {
        Code = code;
    }
}
