using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка каталога сервисов администратора (п. 10.6 ТЗ): название, категория, плата,
/// статус активности, дата обновления и подсказки кнопок действий.
/// </summary>
public sealed class ServiceRowViewModel
{
    /// <summary>Создаёт строку по сервису из services.list.</summary>
    public ServiceRowViewModel(ServiceDto service)
    {
        ArgumentNullException.ThrowIfNull(service);

        Service = service;
        FeeText = service.MonthlyFee == 0m
            ? "Бесплатно"
            : $"{MoneyConverter.Format(service.MonthlyFee)} BYN / мес";
        UpdatedText = LocalDateConverter.Format(service.UpdatedAt);
        StatusText = service.IsActive ? "Активен" : "Неактивен";
        ToggleText = service.IsActive ? "Деактивировать" : "Активировать";
        Category = service.Category;
    }

    /// <summary>Сервис из ответа сервера.</summary>
    public ServiceDto Service { get; }

    /// <summary>Идентификатор сервиса.</summary>
    public int Id => Service.Id;

    /// <summary>Название.</summary>
    public string Name => Service.Name;

    /// <summary>Категория (одна из Constants.ServiceCategories).</summary>
    public string Category { get; }

    /// <summary>Плата: «Бесплатно» или «2,50 BYN / мес».</summary>
    public string FeeText { get; }

    /// <summary>Сервис показывается в каталоге клиента.</summary>
    public bool IsActive => Service.IsActive;

    /// <summary>Статус по-русски: «Активен» или «Неактивен».</summary>
    public string StatusText { get; }

    /// <summary>Дата последнего изменения: «02.12.2026 14:35».</summary>
    public string UpdatedText { get; }

    /// <summary>Подсказка кнопки смены активности.</summary>
    public string ToggleText { get; }
}
