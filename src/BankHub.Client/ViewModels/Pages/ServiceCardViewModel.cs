using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Карточка каталога сервисов (п. 10.4 ТЗ): категория, название, описание, плата, требования
/// и состояние подключения — от него зависит кнопка карточки.
/// </summary>
public sealed class ServiceCardViewModel
{
    /// <summary>Создаёт карточку по сервису каталога.</summary>
    public ServiceCardViewModel(ServiceDto service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Service = service;
        FeeText = service.MonthlyFee <= 0m
            ? "Бесплатно"
            : $"{MoneyConverter.Format(service.MonthlyFee, "BYN")} / мес";
    }

    /// <summary>Сервис, который показывает карточка (передаётся в диалог подключения).</summary>
    public ServiceDto Service { get; }

    /// <summary>Название сервиса.</summary>
    public string Name => Service.Name;

    /// <summary>Описание сервиса (показывается не длиннее трёх строк).</summary>
    public string Description => Service.Description;

    /// <summary>Категория сервиса (бейдж карточки).</summary>
    public string Category => Service.Category;

    /// <summary>Плата: «Бесплатно» или «2,50 BYN / мес» (п. 10.4 ТЗ).</summary>
    public string FeeText { get; }

    /// <summary>Требования сервиса; пустая строка, если их нет.</summary>
    public string RequirementsText => Service.Requirements ?? string.Empty;

    /// <summary>Есть ли требования для показа строкой «Требования: …».</summary>
    public bool HasRequirements => !string.IsNullOrWhiteSpace(Service.Requirements);

    /// <summary>Сервис уже подключён — кнопка «✓ Подключено» неактивна.</summary>
    public bool IsConnected => Service.IsConnected;

    /// <summary>По сервису уже есть заявка — кнопка «Заявка на рассмотрении» неактивна.</summary>
    public bool IsPending => Service.HasPendingApplication;

    /// <summary>Можно подать заявку: сервис не подключён и заявки ещё нет.</summary>
    public bool CanApply => !Service.IsConnected && !Service.HasPendingApplication;
}
