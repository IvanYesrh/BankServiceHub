namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка таблицы «название — количество» на странице «Обзор» администратора (п. 10.6 ТЗ):
/// роли пользователей, статусы заявок и операции за день.
/// </summary>
public sealed class CountRowViewModel
{
    /// <summary>Создаёт строку с готовым названием и количеством.</summary>
    public CountRowViewModel(string name, int count)
    {
        Name = name ?? string.Empty;
        Count = count;
    }

    /// <summary>Название строки: «Клиент», «Одобрена» или дата «02.12.2026».</summary>
    public string Name { get; }

    /// <summary>Количество записей.</summary>
    public int Count { get; }
}
