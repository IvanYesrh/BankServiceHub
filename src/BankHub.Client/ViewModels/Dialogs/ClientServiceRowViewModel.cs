using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Строка списка «Сервисы» в карточке клиента (п. 10.5 ТЗ): название, категория, плата,
/// бейдж статуса подключения и дата подключения.
/// </summary>
public sealed class ClientServiceRowViewModel
{
    /// <summary>Создаёт строку по подключению сервиса из clients.get.</summary>
    public ClientServiceRowViewModel(ClientServiceDto service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Service = service;
    }

    /// <summary>Подключение сервиса целиком.</summary>
    public ClientServiceDto Service { get; }

    /// <summary>Название сервиса.</summary>
    public string NameText => Service.ServiceName;

    /// <summary>Категория сервиса.</summary>
    public string CategoryText => Service.Category;

    /// <summary>Плата за сервис: «Бесплатно» или «2,50 BYN / мес».</summary>
    public string FeeText => Service.MonthlyFee <= 0m
        ? "Бесплатно"
        : $"{MoneyConverter.Format(Service.MonthlyFee, "BYN")} / мес";

    /// <summary>Статус подключения — для бейджа.</summary>
    public ClientServiceStatus Status => Service.Status;

    /// <summary>Статус подключения по-русски для бейджа.</summary>
    public string StatusText => EnumRuConverter.Translate(Service.Status);

    /// <summary>Дата подключения в локальном времени.</summary>
    public string ConnectedText => LocalDateConverter.Format(Service.ConnectedAt, dateOnly: true);

    /// <summary>Дата следующего начисления (S16b) или «—» у бесплатных сервисов.</summary>
    public string NextChargeText => Service.NextChargeAt is DateTime nextCharge
        ? LocalDateConverter.Format(nextCharge, dateOnly: true)
        : "—";
}
