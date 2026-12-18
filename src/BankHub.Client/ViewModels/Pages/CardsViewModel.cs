using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Карты» (расширение S16j): виртуальные карты клиента. Карта выпускается на выбранный счёт
/// (одна карта на счёт, не больше Constants.MaxCardsPerClient), клиент может её заблокировать и
/// разблокировать. В списке видна только маска; с расширения S17 владелец может показать полные
/// реквизиты карты, а CVV увидеть один раз — сразу после выпуска — и оплатить покупку с карты.
/// С расширения S18 клиент может запросить новый CVV в SMS: запрос подтверждается одноразовым кодом,
/// сервер выпускает новый код (прежний перестаёт действовать) и пишет выдачу в аудит.
/// </summary>
public sealed class CardsViewModel : PageViewModel
{
    /// <summary>Подпись пункта меню и заголовок страницы.</summary>
    public const string MenuTitle = "Карты";

    private readonly AsyncRelayCommand _issueCommand;
    private readonly AsyncRelayCommand _blockCommand;
    private readonly AsyncRelayCommand _unblockCommand;
    private readonly AsyncRelayCommand _revealCommand;
    private readonly AsyncRelayCommand _payCommand;
    private readonly AsyncRelayCommand _cvvCommand;

    /// <summary>Создаёт страницу карт; список загружается при открытии.</summary>
    public CardsViewModel()
    {
        Cards = [];
        _issueCommand = new AsyncRelayCommand(_ => IssueAsync());
        _blockCommand = new AsyncRelayCommand(parameter => BlockAsync(parameter as CardRowViewModel));
        _unblockCommand = new AsyncRelayCommand(parameter => UnblockAsync(parameter as CardRowViewModel));
        _revealCommand = new AsyncRelayCommand(parameter => RevealAsync(parameter as CardRowViewModel));
        _payCommand = new AsyncRelayCommand(parameter => PayAsync(parameter as CardRowViewModel));
        _cvvCommand = new AsyncRelayCommand(parameter => RequestCvvAsync(parameter as CardRowViewModel));
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Карты клиента, сначала новые.</summary>
    public ObservableCollection<CardRowViewModel> Cards { get; }

    /// <summary>Есть ли карты (иначе пустое состояние).</summary>
    public bool HasCards => Cards.Count > 0;

    /// <summary>Подсказка о правилах выпуска.</summary>
    public string IssueHint =>
        $"Одна карта на счёт, не больше {Constants.MaxCardsPerClient} карт; срок действия — {Constants.CardValidityYears} года. "
        + "CVV показывается один раз при выпуске; если он забыт, новый можно запросить в SMS. "
        + "Полный номер — по кнопке «Реквизиты».";

    /// <summary>Кнопка «Выпустить карту»: открывает диалог выбора счёта.</summary>
    public ICommand IssueCommand => _issueCommand;

    /// <summary>Кнопка «Заблокировать» на карточке.</summary>
    public ICommand BlockCommand => _blockCommand;

    /// <summary>Кнопка «Разблокировать» на карточке.</summary>
    public ICommand UnblockCommand => _unblockCommand;

    /// <summary>Кнопка «Реквизиты» на карточке: полный номер и срок действия (расширение S17).</summary>
    public ICommand RevealCommand => _revealCommand;

    /// <summary>Кнопка «Оплатить» на карточке: платёж в пользу поставщика услуг (расширение S17).</summary>
    public ICommand PayCommand => _payCommand;

    /// <summary>Кнопка «CVV в SMS» на карточке: запрос нового CVV с подтверждением кодом (расширение S18).</summary>
    public ICommand CvvCommand => _cvvCommand;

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

        // CVV приходит только в ответе на выпуск: показываем его один раз и больше не храним
        var issued = dialog.Result;
        if (issued is not null)
        {
            await DialogService.Instance.ConfirmAsync(
                "Карта выпущена",
                $"Карта {issued.Card.MaskedNumber} выпущена на счёт {AccountNumberFormatter.Format(issued.Card.AccountNumber)}.\n\n"
                + $"CVV: {issued.Cvv}\n\n"
                + "Код показывается только сейчас: банк хранит лишь его хеш. Запомните или сохраните его; "
                + "если код забыт, новый CVV можно запросить в SMS на этой странице.",
                "Понятно");
        }

        ToastService.Instance.Success("Карта выпущена", "Реквизиты появятся в списке карт.");
        await ReloadAsync();
    }

    // Полные реквизиты карты: номер, срок и держатель (cards.reveal); выдача пишется в аудит
    private async Task RevealAsync(CardRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        IsBusy = true;
        CardRevealDto details;
        try
        {
            details = await AppState.Api.CardsRevealAsync(new IdRequest { Id = row.Id });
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

        var number = string.Join(' ', Enumerable.Range(0, 4).Select(i => details.Number.Substring(i * 4, 4)));
        await DialogService.Instance.ConfirmAsync(
            "Реквизиты карты",
            $"Номер: {number}\n"
            + $"Срок действия: {details.Expiry}\n"
            + $"Держатель: {details.HolderName}\n"
            + $"Счёт: {AccountNumberFormatter.Format(details.AccountNumber)} · {details.Currency}\n\n"
            + "CVV банк не хранит: его можно было увидеть при выпуске карты или получить новый в SMS "
            + "по кнопке «CVV в SMS».",
            "Закрыть");
    }

    // Оплата с карты: диалог собирает поставщика, лицевой счёт, сумму и CVV, затем cards.pay
    private async Task PayAsync(CardRowViewModel? row)
    {
        if (row is null || !row.CanPay)
        {
            return;
        }

        List<PayeeDto> payees;
        try
        {
            payees = await AppState.Api.PaymentsPayeesAsync(new PayeesQuery());
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        if (payees.Count == 0)
        {
            ToastService.Instance.Error("Нет поставщиков", "Справочник поставщиков услуг пуст.");
            return;
        }

        var dialog = new CardPayDialogViewModel(row, payees);
        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        var request = dialog.BuildRequest();
        var summary = $"Карта {row.MaskedNumber}\n"
                      + $"Поставщик: {dialog.SelectedPayee!.Name}\n"
                      + $"Лицевой счёт: {request.PayerAccount}\n"
                      + $"Сумма: {MoneyConverter.Format(request.Amount, row.Item.Currency)}";

        IsBusy = true;
        try
        {
            var result = await SubmitPayAsync(request, summary);
            if (result is not null)
            {
                ToastService.Instance.Success("Оплата выполнена",
                    $"{result.PayeeName}: {MoneyConverter.Format(result.Amount, result.Currency)}");
                await ReloadAsync();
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
    }

    // Сервер требует одноразовый код: окно подтверждения повторяет оплату с тем же ключом запроса
    private static async Task<TransactionDto?> SubmitPayAsync(CardPayRequest request, string summary)
    {
        // Одно подтверждение за раз: новый запрос обесценил бы код уже открытой операции
        if (DialogService.Instance.HasPendingConfirmation)
        {
            DialogService.Instance.ActivatePendingConfirmation();
            ToastService.Instance.Warning("Подтверждение операции",
                "Сначала завершите или отмените подтверждение в открытом окне.");
            return null;
        }

        try
        {
            return await AppState.Api.CardsPayAsync(request);
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.OtpRequired)
        {
            var dialog = OtpDialogViewModel.ForCardPay(request, summary);
            if (await DialogService.Instance.ShowNonModalAsync(dialog))
            {
                return dialog.TransactionResult;
            }

            if (dialog.FailureMessage is { } failure)
            {
                ToastService.Instance.Error("Ошибка", failure);
            }

            return null;
        }
    }

    // Новый CVV в SMS (расширение S18): подтверждение, затем cards.cvvRequest. Запрос подтверждается
    // одноразовым кодом в отдельном окне; сам CVV приходит только в SMS и в ответе не передаётся.
    private async Task RequestCvvAsync(CardRowViewModel? row)
    {
        if (row is null || !row.CanRequestCvv)
        {
            return;
        }

        if (!await DialogService.Instance.ConfirmAsync(
                "Запрос нового CVV",
                $"На номер телефона из вашего профиля придёт SMS с новым CVV карты {row.MaskedNumber}.\n\n"
                + "Прежний CVV перестанет действовать. Запрос подтверждается одноразовым кодом, "
                + $"не чаще {Constants.CvvSmsDailyLimit} раз в сутки.",
                "Запросить CVV"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await SubmitCvvAsync(row);
            if (result is not null)
            {
                ToastService.Instance.Success("CVV отправлен",
                    $"SMS с новым CVV карты {result.MaskedNumber} отправлено на номер {result.Phone}. "
                    + $"Осталось запросов на сегодня: {result.RemainingToday}.");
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
    }

    private static async Task<CardCvvResultDto?> SubmitCvvAsync(CardRowViewModel row)
    {
        if (DialogService.Instance.HasPendingConfirmation)
        {
            DialogService.Instance.ActivatePendingConfirmation();
            ToastService.Instance.Warning("Подтверждение операции",
                "Сначала завершите или отмените подтверждение в открытом окне.");
            return null;
        }

        var request = new CardCvvRequest { CardId = row.Id };
        var summary = $"Запрос нового CVV карты {row.MaskedNumber}\n"
                      + "SMS придёт на номер телефона из профиля; прежний CVV перестанет действовать.";
        try
        {
            return await AppState.Api.CardsCvvRequestAsync(request);
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.OtpRequired)
        {
            var dialog = OtpDialogViewModel.ForCardCvv(request, summary);
            if (await DialogService.Instance.ShowNonModalAsync(dialog))
            {
                return dialog.CvvResult;
            }

            if (dialog.FailureMessage is { } failure)
            {
                ToastService.Instance.Error("Ошибка", failure);
            }

            return null;
        }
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
