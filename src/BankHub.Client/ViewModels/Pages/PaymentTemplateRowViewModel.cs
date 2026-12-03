using BankHub.Client.Infrastructure;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Строка списка шаблонов платежей (расширение S16h): поставщик, лицевой счёт, сумма последнего платежа
/// и кнопки «Подставить» и «Удалить».
/// </summary>
public sealed class PaymentTemplateRowViewModel
{
    private readonly Action<PaymentTemplateRowViewModel> _apply;

    /// <summary>Создаёт строку по шаблону из payments.templates; apply — подстановка в форму.</summary>
    public PaymentTemplateRowViewModel(PaymentTemplateDto template, Action<PaymentTemplateRowViewModel> apply)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(apply);

        Item = template;
        _apply = apply;
        ApplyCommand = new RelayCommand(_ => _apply(this));
    }

    /// <summary>Шаблон с сервера.</summary>
    public PaymentTemplateDto Item { get; }

    /// <summary>Идентификатор шаблона (для payments.templateDelete).</summary>
    public int Id => Item.Id;

    /// <summary>Название поставщика.</summary>
    public string PayeeName => Item.PayeeName;

    /// <summary>Категория поставщика.</summary>
    public string CategoryText => Item.PayeeCategory;

    /// <summary>Лицевой счёт плательщика у поставщика.</summary>
    public string PayerAccount => Item.PayerAccount;

    /// <summary>Сумма последнего платежа: «25,60 BYN» или «Сумма не задана».</summary>
    public string AmountText => Item.Amount is { } amount
        ? MoneyConverter.Format(amount, "BYN")
        : "Сумма не задана";

    /// <summary>Дата последнего платежа по шаблону.</summary>
    public string UpdatedText => LocalDateConverter.Format(Item.CreatedAt, dateOnly: true);

    /// <summary>Кнопка «Подставить»: заполняет форму платежа значениями шаблона.</summary>
    public RelayCommand ApplyCommand { get; }
}
