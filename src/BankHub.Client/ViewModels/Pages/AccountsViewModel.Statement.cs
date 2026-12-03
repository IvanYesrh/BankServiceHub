using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Часть 4 страницы «Счета и операции»: кнопка «Выписка» открывает диалог документа
/// с остатками и оборотами за период (расширение S16e). Период диалога повторяет фильтры истории.
/// Вынесена отдельным файлом по п. 11.1 ТЗ.
/// </summary>
public sealed partial class AccountsViewModel
{
    private AsyncRelayCommand? _statementCommand;

    /// <summary>Кнопка «Выписка»: документ по выбранному счёту за период фильтра.</summary>
    public ICommand StatementCommand => _statementCommand ??= new AsyncRelayCommand(_ => OpenStatementAsync());

    private async Task OpenStatementAsync()
    {
        if (_selectedAccount is not { } account)
        {
            ToastService.Instance.Warning("Выберите счёт", "Выписка доступна для выбранного счёта.");
            return;
        }

        // Период из фильтров истории (если задан) подставляется в диалог; результат диалога не важен
        await DialogService.Instance.ShowAsync(new StatementDialogViewModel(account, _fromDate, _toDate));
    }
}
