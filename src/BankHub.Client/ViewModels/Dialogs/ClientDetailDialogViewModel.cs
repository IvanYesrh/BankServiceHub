using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Dialogs;

/// <summary>
/// Карточка клиента оператора (п. 10.5 ТЗ): шапка с ФИО, статусом и статусом проверки (S16g),
/// контакты, счета с пополнением и сменой лимита, подключённые сервисы, проверка клиента и блокировка.
/// После каждого действия данные перезагружаются через clients.get, поэтому карточка всегда
/// показывает состояние сервера.
/// </summary>
public sealed class ClientDetailDialogViewModel : DialogViewModel
{
    private const string Empty = "—";

    private readonly AsyncRelayCommand _depositCommand;
    private readonly AsyncRelayCommand _limitCommand;
    private readonly AsyncRelayCommand _blockCommand;
    private readonly AsyncRelayCommand _verifyCommand;
    private ClientDetailDto _detail;

    /// <summary>Создаёт карточку по ответу clients.get.</summary>
    public ClientDetailDialogViewModel(ClientDetailDto detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        _detail = detail;
        Accounts = [];
        Services = [];
        _depositCommand = new AsyncRelayCommand(parameter => DepositAsync(parameter as ClientAccountRowViewModel));
        _limitCommand = new AsyncRelayCommand(parameter => ChangeLimitAsync(parameter as ClientAccountRowViewModel));
        _blockCommand = new AsyncRelayCommand(_ => ToggleBlockAsync());
        _verifyCommand = new AsyncRelayCommand(_ => VerifyAsync(), _ => IsPending);
        Apply(detail);
    }

    /// <inheritdoc />
    public override string Title => "Карточка клиента";

    /// <inheritdoc />
    public override string ConfirmText => "Закрыть";

    /// <summary>Данные клиента; после действий заменяются свежим ответом clients.get.</summary>
    public ClientDto Client => _detail.Client;

    /// <summary>Статус клиента — для бейджа, кнопок блокировки и подписи.</summary>
    public UserStatus Status => Client.Status;

    /// <summary>ФИО клиента.</summary>
    public string FullNameText => Client.FullName;

    /// <summary>Логин клиента строкой «Логин: …».</summary>
    public string LoginText => $"Логин: {Client.Login}";

    /// <summary>Статус клиента по-русски (бейдж).</summary>
    public string StatusText => EnumRuConverter.Translate(Client.Status);

    /// <summary>Клиент заблокирован — кнопка меняется на «Разблокировать».</summary>
    public bool IsBlocked => Client.Status == UserStatus.Blocked;

    /// <summary>Статус проверки клиента банком (S16g) — для второго бейджа.</summary>
    public ClientStatus Verification => Client.Verification;

    /// <summary>Статус проверки по-русски: «Проверен» или «На проверке».</summary>
    public string VerificationText => EnumRuConverter.Translate(Client.Verification);

    /// <summary>Клиент ждёт проверки — показывается кнопка «Проверить клиента».</summary>
    public bool IsPending => Client.Verification == ClientStatus.Pending;

    /// <summary>Телефон клиента.</summary>
    public string PhoneText => TextOrEmpty(Client.Phone);

    /// <summary>Электронная почта клиента.</summary>
    public string EmailText => TextOrEmpty(Client.Email);

    /// <summary>Серия и номер паспорта.</summary>
    public string PassportText => TextOrEmpty(Client.Passport);

    /// <summary>Дата рождения в локальном времени.</summary>
    public string BirthDateText => LocalDateConverter.Format(Client.BirthDate, dateOnly: true);

    /// <summary>Адрес клиента.</summary>
    public string AddressText => TextOrEmpty(Client.Address);

    /// <summary>Дата регистрации клиента.</summary>
    public string RegisteredText => LocalDateConverter.Format(Client.CreatedAt, dateOnly: true);

    /// <summary>Счета клиента для таблицы карточки.</summary>
    public ObservableCollection<ClientAccountRowViewModel> Accounts { get; }

    /// <summary>Подключённые сервисы клиента.</summary>
    public ObservableCollection<ClientServiceRowViewModel> Services { get; }

    /// <summary>Есть ли счета (иначе пустое состояние в блоке «Счета»).</summary>
    public bool HasAccounts => Accounts.Count > 0;

    /// <summary>Есть ли подключённые сервисы (иначе пустое состояние).</summary>
    public bool HasServices => Services.Count > 0;

    /// <summary>Кнопка «Пополнить» в строке счёта.</summary>
    public ICommand DepositCommand => _depositCommand;

    /// <summary>Кнопка «Лимит» в строке счёта.</summary>
    public ICommand LimitCommand => _limitCommand;

    /// <summary>Кнопка «Заблокировать»/«Разблокировать» в шапке карточки.</summary>
    public ICommand BlockCommand => _blockCommand;

    /// <summary>Кнопка «Проверить клиента» в шапке карточки (clients.verify, S16g).</summary>
    public ICommand VerifyCommand => _verifyCommand;

    /// <summary>Карточка — только для чтения: подтверждение просто закрывает окно.</summary>
    public override Task<bool> ConfirmAsync()
    {
        return Task.FromResult(true);
    }

    // Ошибки сервера уходят в плашку кнопки блокировки; здесь — перезагрузка карточки
    private async Task ToggleBlockAsync()
    {
        var blocking = !IsBlocked;
        var dialog = new BlockReasonDialogViewModel(
            blocking ? "Блокировка клиента" : "Разблокировка клиента",
            $"{Client.FullName} ({Client.Login})",
            blocking,
            reason => AppState.Api.ClientsSetBlockedAsync(new SetBlockedRequest
            {
                Id = Client.Id,
                Blocked = blocking,
                Reason = reason
            }));

        if (!await DialogService.Instance.ShowAsync(dialog))
        {
            return;
        }

        ToastService.Instance.Success(
            blocking ? "Клиент заблокирован" : "Клиент разблокирован",
            Client.FullName);
        await RefreshAsync();
    }

    private async Task VerifyAsync()
    {
        IsBusy = true;
        try
        {
            await AppState.Api.ClientsVerifyAsync(new IdRequest { Id = Client.Id });
            ToastService.Instance.Success("Клиент проверен", $"{Client.FullName}: операции по счетам разрешены");
            await RefreshAsync();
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

    private async Task DepositAsync(ClientAccountRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (!await DialogService.Instance.ShowAsync(new DepositDialogViewModel(row.Account)))
        {
            return;
        }

        ToastService.Instance.Success("Счёт пополнен", row.NumberText);
        await RefreshAsync();
    }

    private async Task ChangeLimitAsync(ClientAccountRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (!await DialogService.Instance.ShowAsync(new LimitDialogViewModel(row.Account)))
        {
            return;
        }

        ToastService.Instance.Success("Лимит изменён", row.NumberText);
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            var detail = await AppState.Api.ClientsGetAsync(new IdRequest { Id = Client.Id });
            _detail = detail;
            Apply(detail);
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

    private void Apply(ClientDetailDto detail)
    {
        Accounts.Clear();
        foreach (var account in detail.Accounts)
        {
            Accounts.Add(new ClientAccountRowViewModel(account));
        }

        Services.Clear();
        foreach (var service in detail.Services)
        {
            Services.Add(new ClientServiceRowViewModel(service));
        }

        OnPropertyChanged(nameof(Client));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(FullNameText));
        OnPropertyChanged(nameof(LoginText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsBlocked));
        OnPropertyChanged(nameof(Verification));
        OnPropertyChanged(nameof(VerificationText));
        OnPropertyChanged(nameof(IsPending));
        _verifyCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(PhoneText));
        OnPropertyChanged(nameof(EmailText));
        OnPropertyChanged(nameof(PassportText));
        OnPropertyChanged(nameof(BirthDateText));
        OnPropertyChanged(nameof(AddressText));
        OnPropertyChanged(nameof(RegisteredText));
        OnPropertyChanged(nameof(HasAccounts));
        OnPropertyChanged(nameof(HasServices));
    }

    private static string TextOrEmpty(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? Empty : text;
    }
}
