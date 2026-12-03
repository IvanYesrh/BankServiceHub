using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Карты» (расширение S16j): виртуальные карты клиента. Карта выпускается на выбранный счёт
/// (одна карта на счёт, не больше Constants.MaxCardsPerClient), клиент может её заблокировать и
/// разблокировать. Полный номер не показывается — только маска, срок действия и состояние.
/// </summary>
public sealed class CardsViewModel : PageViewModel
{
    /// <summary>Подпись пункта меню и заголовок страницы.</summary>
    public const string MenuTitle = "Карты";

    private readonly AsyncRelayCommand _issueCommand;
    private readonly AsyncRelayCommand _blockCommand;
    private readonly AsyncRelayCommand _unblockCommand;
    private bool _isBusy;

    /// <summary>Создаёт страницу карт; список загружается при открытии.</summary>
    public CardsViewModel()
    {
        Cards = [];
        _issueCommand = new AsyncRelayCommand(_ => IssueAsync(), _ => !IsBusy);
        _blockCommand = new AsyncRelayCommand(parameter => BlockAsync(parameter as CardRowViewModel), _ => !IsBusy);
        _unblockCommand = new AsyncRelayCommand(parameter => UnblockAsync(parameter as CardRowViewModel), _ => !IsBusy);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Карты клиента, сначала новые.</summary>
    public ObservableCollection<CardRowViewModel> Cards { get; }

    /// <summary>Идёт запрос к серверу: кнопки недоступны.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                _issueCommand.RaiseCanExecuteChanged();
                _blockCommand.RaiseCanExecuteChanged();
                _unblockCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Есть ли карты (иначе пустое состояние).</summary>
    public bool HasCards => Cards.Count > 0;

    /// <summary>Подсказка о правилах выпуска.</summary>
    public string IssueHint =>
        $"Одна карта на счёт, не больше {Constants.MaxCardsPerClient} карт; срок действия — {Constants.CardValidityYears} года.";

    /// <summary>Кнопка «Выпустить карту»: открывает диалог выбора счёта.</summary>
    public ICommand IssueCommand => _issueCommand;

    /// <summary>Кнопка «Заблокировать» на карточке.</summary>
    public ICommand BlockCommand => _blockCommand;

    /// <summary>Кнопка «Разблокировать» на карточке.</summary>
    public ICommand UnblockCommand => _unblockCommand;

    /// <inheritdoc />
    public override async Task LoadAsync()
    {
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        IsBusy = true;
        try
        {
            var cards = await AppState.Api.CardsMyAsync();

            Cards.Clear();
            foreach (var card in cards)
            {
                Cards.Add(new CardRowViewModel(card));
            }
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }

        OnPropertyChanged(nameof(HasCards));
    }

    // Выпуск: диалог с выбором счёта, затем cards.issue и обновление списка
    private async Task IssueAsync()
    {
        IsBusy = true;
        List<AccountDto> accounts;
        try
        {
            accounts = await AppState.Api.AccountsMyAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }
        finally
        {
            IsBusy = false;
        }

        if (accounts.Count == 0)
        {
            ToastService.Instance.Error("Нет счетов", "Сначала откройте счёт — карта выпускается к счёту.");
            return;
        }

        var dialog = new IssueCardDialogViewModel(accounts);
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success("Карта выпущена", "Реквизиты появятся в списке карт.");
        await ReloadAsync();
    }

    // Блокировка: подтверждение, затем cards.setBlocked с IsBlocked = true
    private async Task BlockAsync(CardRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (!await DialogService.Instance.ConfirmAsync(
                "Блокировка карты",
                $"Заблокировать карту {row.MaskedNumber}? Операции по ней будут приостановлены до разблокировки.",
                "Заблокировать",
                isDanger: true))
        {
            return;
        }

        await SetBlockedAsync(row, true);
    }

    // Разблокировка: подтверждение не нужно, действие безопасно и обратимо
    private async Task UnblockAsync(CardRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await SetBlockedAsync(row, false);
    }

    private async Task SetBlockedAsync(CardRowViewModel row, bool isBlocked)
    {
        IsBusy = true;
        try
        {
            await AppState.Api.CardsSetBlockedAsync(new CardBlockRequest { Id = row.Id, IsBlocked = isBlocked });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }
        finally
        {
            IsBusy = false;
        }

        ToastService.Instance.Success(isBlocked ? "Карта заблокирована" : "Карта разблокирована", row.MaskedNumber);
        await ReloadAsync();
    }
}
