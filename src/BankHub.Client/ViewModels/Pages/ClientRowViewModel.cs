using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка списка «Клиенты» (п. 10.5 ТЗ): ФИО, логин, телефон, паспорт, число счетов и сервисов,
/// статус и дата регистрации. Используется страницей «Клиенты».
/// </summary>
public sealed class ClientRowViewModel
{
    private const string Empty = "—";

    /// <summary>Создаёт строку по клиенту из clients.search.</summary>
    public ClientRowViewModel(ClientListItemDto client)
    {
        ArgumentNullException.ThrowIfNull(client);
        Client = client;
    }

    /// <summary>Клиент целиком: из него берутся статус для бейджа и остальные поля.</summary>
    public ClientListItemDto Client { get; }

    /// <summary>Идентификатор клиента (передаётся в clients.get).</summary>
    public int ClientId => Client.ClientId;

    /// <summary>ФИО клиента.</summary>
    public string FullName => Client.FullName;

    /// <summary>Логин клиента.</summary>
    public string Login => Client.Login;

    /// <summary>Телефон в формате +375XXXXXXXXX.</summary>
    public string PhoneText => TextOrEmpty(Client.Phone);

    /// <summary>Серия и номер паспорта.</summary>
    public string PassportText => TextOrEmpty(Client.Passport);

    /// <summary>Число счетов клиента.</summary>
    public string AccountsText => Client.AccountsCount.ToString();

    /// <summary>Число подключённых сервисов.</summary>
    public string ServicesText => Client.ServicesCount.ToString();

    /// <summary>Статус учётной записи — для бейджа.</summary>
    public UserStatus Status => Client.Status;

    /// <summary>Статус по-русски для бейджа.</summary>
    public string StatusText => EnumRuConverter.Translate(Client.Status);

    /// <summary>Статус проверки клиента банком (S16g) — для второго бейджа.</summary>
    public ClientStatus Verification => Client.Verification;

    /// <summary>Статус проверки по-русски: «Проверен» или «На проверке».</summary>
    public string VerificationText => EnumRuConverter.Translate(Client.Verification);

    /// <summary>Клиент ждёт проверки — доступна кнопка «Проверить».</summary>
    public bool IsPending => Client.Verification == ClientStatus.Pending;

    /// <summary>Дата регистрации в локальном времени.</summary>
    public string RegisteredText => LocalDateConverter.Format(Client.CreatedAt, dateOnly: true);

    private static string TextOrEmpty(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? Empty : text;
    }
}
