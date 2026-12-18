using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Перевод» (п. 8.3 и 10.4 ТЗ): перевод между своими счетами и другому клиенту,
/// подтверждение, панель успеха. Поля ввода и их ошибки — в части 2, отправка — в части 3.
/// </summary>
public sealed partial class TransferViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Перевод";

    private readonly AsyncRelayCommand _executeCommand;
    private readonly RelayCommand _newTransferCommand;
    private readonly RelayCommand _openHistoryCommand;

    private AccountDto? _selectedAccount;
    private AccountDto? _selectedTargetAccount;
    private bool _isOwnTransfer = true;
    private bool _isCompleted;
    private string _completedAmountText = string.Empty;
    private string _completedRecipientText = string.Empty;
    private string _completedBalanceText = string.Empty;
    private string _completedCommissionText = string.Empty;

    // Правила комиссии, полученные от сервера в sys.ping (S16c); 0 — комиссии нет
    private decimal _commissionPercent;
    private decimal _commissionMin;
    private decimal _commissionMax;

    // Пороги подтверждения кодом из sys.ping (S16f): для BYN и для иностранной валюты (S17); 0 — код для любой суммы
    private decimal _otpThresholdByn;
    private decimal _otpThresholdForeign;

    // Статус проверки клиента из profile.get (S16g); до проверки переводы недоступны
    private ClientStatus _verification = ClientStatus.Verified;
    private string _commissionText = string.Empty;
    private string _totalText = string.Empty;
    private bool _hasCommission;

    /// <summary>Создаёт страницу перевода; счета загружаются при открытии.</summary>
    public TransferViewModel()
    {
        Accounts = [];
        TargetAccounts = [];
        _executeCommand = new AsyncRelayCommand(_ => ExecuteAsync());
        _newTransferCommand = new RelayCommand(_ => ResetForm());
        _openHistoryCommand = new RelayCommand(_ => OpenHistory());
    }

    /// <summary>Заголовок страницы в шапке окна.</summary>
    public override string Title => MenuTitle;

    /// <summary>Счета клиента (источник перевода).</summary>
    public ObservableCollection<AccountDto> Accounts { get; }

    /// <summary>Свои счета той же валюты без счёта-источника (для перевода между своими).</summary>
    public ObservableCollection<AccountDto> TargetAccounts { get; }

    /// <summary>Счёт-источник.</summary>
    public AccountDto? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (!SetProperty(ref _selectedAccount, value))
            {
                return;
            }

            RefreshTargets();
            NotifyAccountFields();
            RefreshCommissionPreview();
        }
    }

    /// <summary>Счёт получателя при переводе между своими счетами.</summary>
    public AccountDto? SelectedTargetAccount
    {
        get => _selectedTargetAccount;
        set => SetProperty(ref _selectedTargetAccount, value);
    }

    /// <summary>Вкладка «Между своими счетами» (иначе — «Другому клиенту»).</summary>
    public bool IsOwnTransfer
    {
        get => _isOwnTransfer;
        set
        {
            if (!SetProperty(ref _isOwnTransfer, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsExternalTransfer));
            ClearErrors();
            RefreshCommissionPreview();
        }
    }

    /// <summary>Вкладка «Другому клиенту»; запись true переключает вкладку, запись false игнорируется.</summary>
    public bool IsExternalTransfer
    {
        get => !_isOwnTransfer;
        set
        {
            if (value)
            {
                IsOwnTransfer = false;
            }
        }
    }

    /// <summary>Валюта выбранного счёта — суффикс поля «Сумма».</summary>
    public string CurrencyText => _selectedAccount?.Currency ?? string.Empty;

    /// <summary>Подсказка под суммой: «Доступно: X · Остаток суточного лимита: Y» (п. 10.4 ТЗ).</summary>
    public string AvailableText => _selectedAccount is { } account
        ? $"Доступно: {MoneyConverter.Format(account.Balance, account.Currency)}"
          + $" · Остаток суточного лимита: {MoneyConverter.Format(Math.Max(0m, account.DailyLimit - account.SpentToday), account.Currency)}"
        : "Доступно: —";

    /// <summary>Есть ли счета той же валюты для перевода между своими (иначе показывается подсказка).</summary>
    public bool HasTargetAccounts => TargetAccounts.Count > 0;

    /// <summary>
    /// Подсказка о подтверждении кодом (S16f): «Переводы от 1 000,00 BYN подтверждаются кодом
    /// из «СМС-центра»». С расширения S18 порог 0 означает, что код нужен для любой суммы.
    /// </summary>
    public string OtpHintText
    {
        get
        {
            var currency = _selectedAccount?.Currency ?? "BYN";
            var threshold = OtpThresholdFor(currency);
            return threshold <= 0m
                ? "Каждый перевод подтверждается одноразовым кодом из «СМС-центра»."
                : $"Переводы от {MoneyConverter.Format(threshold, currency)} "
                  + "подтверждаются одноразовым кодом из «СМС-центра».";
        }
    }

    // Порог подтверждения для валюты счёта: в BYN и в иностранной валюте он разный (расширение S17);
    // 0 — код нужен для любой суммы (расширение S18)
    private decimal OtpThresholdFor(string currency)
    {
        return string.Equals(currency, "BYN", StringComparison.OrdinalIgnoreCase)
            ? _otpThresholdByn
            : _otpThresholdForeign;
    }

    /// <summary>Правило комиссии из настроек сервера (S16c): «Комиссия 1 % от суммы, но не менее 0,50…».</summary>
    public string CommissionHintText =>
        $"{CommissionCalculator.Describe(_commissionPercent, _commissionMin, _commissionMax)} · "
        + "перевод между своими счетами — без комиссии";

    /// <summary>Предупреждение до отправки: «Комиссия: 1,00 BYN» (только для перевода другому клиенту).</summary>
    public string CommissionText
    {
        get => _commissionText;
        private set => SetProperty(ref _commissionText, value);
    }

    /// <summary>Предупреждение до отправки: «Итого к списанию: 101,00 BYN».</summary>
    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    /// <summary>Показывать ли блок с комиссией: перевод другому клиенту с ненулевой комиссией.</summary>
    public bool HasCommission
    {
        get => _hasCommission;
        private set => SetProperty(ref _hasCommission, value);
    }

    /// <summary>Комиссия в панели успеха; пусто, если комиссии не было.</summary>
    public string CompletedCommissionText
    {
        get => _completedCommissionText;
        private set => SetProperty(ref _completedCommissionText, value);
    }

    /// <summary>Показывать ли строку комиссии в панели успеха.</summary>
    public bool HasCompletedCommission => !string.IsNullOrEmpty(_completedCommissionText);

    /// <summary>Перевод выполнен: форма заменяется панелью успеха.</summary>
    public bool IsCompleted
    {
        get => _isCompleted;
        private set
        {
            if (SetProperty(ref _isCompleted, value))
            {
                OnPropertyChanged(nameof(IsFormVisible));
                OnPropertyChanged(nameof(CanSubmit));
            }
        }
    }

    /// <summary>Показывать ли форму (пока перевод не выполнен).</summary>
    public bool IsFormVisible => !_isCompleted;

    /// <summary>
    /// Кнопка «Выполнить перевод» доступна, когда выбран счёт-источник и клиент проверен банком (S16g).
    /// </summary>
    public bool CanSubmit => !_isCompleted && _selectedAccount is not null && !IsPending;

    /// <summary>Проверка данных клиента не завершена: сервер отклонит перевод кодом CLIENT_NOT_VERIFIED.</summary>
    public bool IsPending => _verification == ClientStatus.Pending;

    /// <summary>Причина недоступности переводов до проверки — плашка над формой (S16g).</summary>
    public string PendingHintText =>
        "Проверка данных не завершена: переводы станут доступны после того, как сотрудник банка подтвердит ваши данные.";

    /// <summary>Сумма выполненного перевода для панели успеха.</summary>
    public string CompletedAmountText
    {
        get => _completedAmountText;
        private set => SetProperty(ref _completedAmountText, value);
    }

    /// <summary>Получатель выполненного перевода для панели успеха.</summary>
    public string CompletedRecipientText
    {
        get => _completedRecipientText;
        private set => SetProperty(ref _completedRecipientText, value);
    }

    /// <summary>Новый остаток счёта-источника для панели успеха.</summary>
    public string CompletedBalanceText
    {
        get => _completedBalanceText;
        private set => SetProperty(ref _completedBalanceText, value);
    }

    /// <summary>Кнопка «Выполнить перевод».</summary>
    public ICommand ExecuteCommand => _executeCommand;

    /// <summary>Кнопка «Новый перевод» на панели успеха.</summary>
    public ICommand NewTransferCommand => _newTransferCommand;

    /// <summary>Кнопка «К истории» на панели успеха: открывает счета с этим счётом.</summary>
    public ICommand OpenHistoryCommand => _openHistoryCommand;

    /// <summary>Загружает свои счета; подписывается на push-событие balance.changed.</summary>
    public override async Task LoadAsync()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
        AppState.Api.BalanceChanged += OnBalanceChanged;

        IsBusy = true;
        try
        {
            await LoadVerificationAsync();
            await LoadCommissionRulesAsync();
            await LoadAccountsAsync();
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

    /// <summary>Отписывается от push-событий при уходе со страницы.</summary>
    public override void OnLeave()
    {
        AppState.Api.BalanceChanged -= OnBalanceChanged;
    }

    // Остаток мог измениться на другой странице: обновляем «Доступно» и остаток лимита
    private void OnBalanceChanged(BalanceChangedEvent e)
    {
        _ = ReloadAccountsQuietlyAsync();
    }

    private async Task ReloadAccountsQuietlyAsync()
    {
        try
        {
            await LoadAccountsAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    // Выбор счёта сохраняется по Id: после перезагрузки список приходит новыми объектами
    private async Task LoadAccountsAsync()
    {
        var accounts = await AppState.Api.AccountsMyAsync();
        var keepId = _selectedAccount?.Id;

        Accounts.Clear();
        foreach (var account in accounts)
        {
            Accounts.Add(account);
        }

        _selectedAccount = Accounts.FirstOrDefault(a => a.Id == keepId) ?? Accounts.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedAccount));
        RefreshTargets();
        NotifyAccountFields();
    }

    // Получатели — свои счета той же валюты, кроме источника (п. 10.4 ТЗ)
    private void RefreshTargets()
    {
        var keepId = _selectedTargetAccount?.Id;
        TargetAccounts.Clear();

        if (_selectedAccount is { } source)
        {
            foreach (var account in Accounts)
            {
                if (account.Id != source.Id && account.Currency == source.Currency)
                {
                    TargetAccounts.Add(account);
                }
            }
        }

        SelectedTargetAccount = TargetAccounts.FirstOrDefault(a => a.Id == keepId) ?? TargetAccounts.FirstOrDefault();
        OnPropertyChanged(nameof(HasTargetAccounts));
    }

    private void NotifyAccountFields()
    {
        OnPropertyChanged(nameof(CurrencyText));
        OnPropertyChanged(nameof(AvailableText));
        OnPropertyChanged(nameof(CanSubmit));
        OnPropertyChanged(nameof(OtpHintText));
    }

    // S16g: статус проверки клиента берётся из profile.get — до проверки форма блокируется
    private async Task LoadVerificationAsync()
    {
        try
        {
            var profile = await AppState.Api.ProfileGetAsync();
            _verification = profile.Verification;
        }
        catch (ApiException)
        {
            // Без ответа profile.get форму не блокируем: окончательное решение принимает сервер
            _verification = ClientStatus.Verified;
        }

        OnPropertyChanged(nameof(IsPending));
        OnPropertyChanged(nameof(CanSubmit));
    }

    // Правила комиссии приходят в sys.ping: клиент считает ту же комиссию, что спишет сервер
    private async Task LoadCommissionRulesAsync()
    {
        try
        {
            var ping = await AppState.Api.SysPingAsync();
            _commissionPercent = ping.CommissionPercent;
            _commissionMin = ping.CommissionMin;
            _commissionMax = ping.CommissionMax;
            _otpThresholdByn = ping.OtpThreshold;
            _otpThresholdForeign = ping.OtpForeignThreshold;
        }
        catch (ApiException)
        {
            // Без правил комиссия не показывается: сумму всё равно спишет сервер и вернёт в результате
            _commissionPercent = 0m;
            _commissionMin = 0m;
            _commissionMax = 0m;
            _otpThresholdByn = 0m;
            _otpThresholdForeign = 0m;
        }

        OnPropertyChanged(nameof(CommissionHintText));
        OnPropertyChanged(nameof(OtpHintText));
        RefreshCommissionPreview();
    }

    // Комиссия для суммы и выбранного счёта: 0 для перевода между своими счетами
    private decimal CommissionFor(decimal amount)
    {
        return _isOwnTransfer || _selectedAccount is null
            ? 0m
            : CommissionCalculator.Calculate(amount, _commissionPercent, _commissionMin, _commissionMax);
    }

    // Предупреждение с расчётом обновляется при смене суммы, счёта и вкладки
    private void RefreshCommissionPreview()
    {
        var currency = _selectedAccount?.Currency;

        if (!_isOwnTransfer && currency is not null && TryParseAmount(out var amount))
        {
            var commission = CommissionFor(amount);
            HasCommission = commission > 0m;
            CommissionText = $"Комиссия: {MoneyConverter.Format(commission, currency)}";
            TotalText = $"Итого к списанию: {MoneyConverter.Format(amount + commission, currency)}";
            return;
        }

        HasCommission = false;
        CommissionText = string.Empty;
        TotalText = string.Empty;
    }
}
