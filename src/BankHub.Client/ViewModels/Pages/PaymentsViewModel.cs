using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Платежи» (расширение S16h): платёж в пользу поставщика услуг по справочнику в духе ЕРИП.
/// Форма собирает счёт списания, поставщика, лицевой счёт и сумму, а список шаблонов позволяет повторить
/// прошлый платёж в один клик. С расширения S16i платёж можно сделать повторяющимся: сервер запоминает
/// расписание и выполняет автоплатёж сам, клиент видит дату ближайшего списания и управляет им.
/// </summary>
public sealed class PaymentsViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Платежи";

    private readonly AsyncRelayCommand _payCommand;
    private readonly AsyncRelayCommand _deleteTemplateCommand;
    private readonly AsyncRelayCommand _toggleAutoPaymentCommand;
    private readonly AsyncRelayCommand _deleteAutoPaymentCommand;
    private readonly RelayCommand _newPaymentCommand;
    private readonly AsyncRelayCommand _receiptCommand;
    private readonly List<PayeeDto> _allPayees = [];

    private string _search = string.Empty;
    private int _categoryIndex;
    private int _repeatIndex;
    private PayeeDto? _selectedPayee;
    private PaymentTemplateRowViewModel? _selectedTemplate;
    private AccountDto? _selectedAccount;
    private string _payerAccount = string.Empty;
    private string _amountText = string.Empty;
    private string _purpose = string.Empty;
    private bool _saveTemplate = true;
    private string? _payerAccountError;
    private string? _amountError;
    private string? _purposeError;
    private bool _isPaid;
    private TransactionDto? _lastPayment;

    /// <summary>Создаёт страницу платежей; справочник и шаблоны загружаются при открытии.</summary>
    public PaymentsViewModel()
    {
        Accounts = [];
        Payees = [];
        Templates = [];
        AutoPayments = [];
        CategoryFilters = ["Все категории", .. Constants.PayeeCategories];
        RepeatFilters = ["Не повторять"];
        foreach (var days in Constants.AutoPaymentPeriods)
        {
            RepeatFilters.Add($"Каждые {days} дней");
        }

        _payCommand = new AsyncRelayCommand(_ => PayAsync(), _ => CanSubmit);
        _deleteTemplateCommand = new AsyncRelayCommand(parameter => DeleteTemplateAsync(parameter as PaymentTemplateRowViewModel));
        _toggleAutoPaymentCommand = new AsyncRelayCommand(parameter => ToggleAutoPaymentAsync(parameter as AutoPaymentRowViewModel));
        _deleteAutoPaymentCommand = new AsyncRelayCommand(parameter => DeleteAutoPaymentAsync(parameter as AutoPaymentRowViewModel));
        _newPaymentCommand = new RelayCommand(_ => ResetForm());
        _receiptCommand = new AsyncRelayCommand(_ => ShowReceiptAsync(), _ => _lastPayment is not null);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Счета клиента для списания (только BYN).</summary>
    public ObservableCollection<AccountDto> Accounts { get; }

    /// <summary>Поставщики услуг текущего фильтра.</summary>
    public ObservableCollection<PayeeDto> Payees { get; }

    /// <summary>Шаблоны платежей клиента.</summary>
    public ObservableCollection<PaymentTemplateRowViewModel> Templates { get; }

    /// <summary>Автоплатежи клиента по расписанию (расширение S16i).</summary>
    public ObservableCollection<AutoPaymentRowViewModel> AutoPayments { get; }

    /// <summary>Варианты периода автоплатежа: «Не повторять» и периоды из Constants.AutoPaymentPeriods.</summary>
    public ObservableCollection<string> RepeatFilters { get; }

    /// <summary>Варианты фильтра по категории поставщика (первый — «Все категории»).</summary>
    public ObservableCollection<string> CategoryFilters { get; }

    /// <summary>Поиск по названию или коду поставщика.</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (SetProperty(ref _search, value ?? string.Empty))
            {
                ApplyPayeeFilter();
            }
        }
    }

    /// <summary>Индекс фильтра по категории: 0 — все категории.</summary>
    public int CategoryIndex
    {
        get => _categoryIndex;
        set
        {
            if (SetProperty(ref _categoryIndex, value))
            {
                ApplyPayeeFilter();
            }
        }
    }

    /// <summary>Выбранный поставщик услуг.</summary>
    public PayeeDto? SelectedPayee
    {
        get => _selectedPayee;
        set
        {
            if (SetProperty(ref _selectedPayee, value))
            {
                OnPropertyChanged(nameof(HasSelectedPayee));
                OnPropertyChanged(nameof(SelectedPayeeText));
                RefreshCanSubmit();
            }
        }
    }

    /// <summary>Поставщик выбран — показываем реквизиты и поля платежа.</summary>
    public bool HasSelectedPayee => _selectedPayee is not null;

    /// <summary>Подпись выбранного поставщика: «Минскводоканал · код 101 · Коммунальные услуги».</summary>
    public string SelectedPayeeText => _selectedPayee is { } payee
        ? $"{payee.Name} · код {payee.Code} · {payee.Category}"
        : string.Empty;

    /// <summary>Счёт списания.</summary>
    public AccountDto? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (SetProperty(ref _selectedAccount, value))
            {
                OnPropertyChanged(nameof(CurrencyText));
                OnPropertyChanged(nameof(AvailableText));
                RefreshCanSubmit();
            }
        }
    }

    /// <summary>Валюта счёта списания — суффикс поля «Сумма».</summary>
    public string CurrencyText => _selectedAccount?.Currency ?? "BYN";

    /// <summary>Подсказка под суммой: «Доступно: … · Остаток суточного лимита: …».</summary>
    public string AvailableText => _selectedAccount is { } account
        ? $"Доступно: {MoneyConverter.Format(account.Balance, account.Currency)}"
          + $" · Остаток суточного лимита: {MoneyConverter.Format(Math.Max(0m, account.DailyLimit - account.SpentToday), account.Currency)}"
        : "Доступно: —";

    /// <summary>Лицевой счёт плательщика у поставщика (номер договора, квартиры, карты).</summary>
    public string PayerAccount
    {
        get => _payerAccount;
        set => SetProperty(ref _payerAccount, value ?? string.Empty);
    }

    /// <summary>Сумма платежа строкой: разбор и проверка при нажатии «Оплатить».</summary>
    public string AmountText
    {
        get => _amountText;
        set
        {
            if (SetProperty(ref _amountText, value ?? string.Empty))
            {
                RefreshCanSubmit();
            }
        }
    }

    /// <summary>Назначение платежа (необязательно: пусто — формируется на сервере).</summary>
    public string Purpose
    {
        get => _purpose;
        set => SetProperty(ref _purpose, value ?? string.Empty);
    }

    /// <summary>Индекс периода автоплатежа: 0 — платёж разовый.</summary>
    public int RepeatIndex
    {
        get => _repeatIndex;
        set
        {
            if (SetProperty(ref _repeatIndex, value))
            {
                OnPropertyChanged(nameof(RepeatHintText));
            }
        }
    }

    /// <summary>Период автоплатежа в днях; 0 — платёж не повторяется.</summary>
    public int RepeatDays => _repeatIndex > 0 && _repeatIndex <= Constants.AutoPaymentPeriods.Length
        ? Constants.AutoPaymentPeriods[_repeatIndex - 1]
        : 0;

    /// <summary>Подсказка под списком периода.</summary>
    public string RepeatHintText => RepeatDays > 0
        ? $"Автоплатёж каждые {RepeatDays} дней: первое списание — через {RepeatDays} дней после этого платежа."
        : "Платёж будет разовым. Автоплатёж списывает сумму сам и приходит уведомлением.";

    /// <summary>Сохранить платёж как шаблон для повторов.</summary>
    public bool SaveTemplate
    {
        get => _saveTemplate;
        set => SetProperty(ref _saveTemplate, value);
    }

    /// <summary>Ошибка под полем «Лицевой счёт».</summary>
    public string? PayerAccountError
    {
        get => _payerAccountError;
        private set
        {
            if (SetProperty(ref _payerAccountError, value))
            {
                OnPropertyChanged(nameof(HasPayerAccountError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Лицевой счёт».</summary>
    public bool HasPayerAccountError => !string.IsNullOrEmpty(_payerAccountError);

    /// <summary>Ошибка под полем «Сумма».</summary>
    public string? AmountError
    {
        get => _amountError;
        private set
        {
            if (SetProperty(ref _amountError, value))
            {
                OnPropertyChanged(nameof(HasAmountError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Сумма».</summary>
    public bool HasAmountError => !string.IsNullOrEmpty(_amountError);

    /// <summary>Ошибка под полем «Назначение».</summary>
    public string? PurposeError
    {
        get => _purposeError;
        private set
        {
            if (SetProperty(ref _purposeError, value))
            {
                OnPropertyChanged(nameof(HasPurposeError));
            }
        }
    }

    /// <summary>Есть ли ошибка под полем «Назначение».</summary>
    public bool HasPurposeError => !string.IsNullOrEmpty(_purposeError);

    /// <summary>Есть ли шаблоны платежей (иначе пустое состояние в блоке «Мои шаблоны»).</summary>
    public bool HasTemplates => Templates.Count > 0;

    /// <summary>Есть ли автоплатежи (иначе пустое состояние в блоке «Автоплатежи»).</summary>
    public bool HasAutoPayments => AutoPayments.Count > 0;

    /// <summary>Кнопка «Оплатить» доступна, когда выбраны поставщик, счёт и введена сумма.</summary>
    public bool CanSubmit => !_isPaid && _selectedPayee is not null && _selectedAccount is not null
                             && !string.IsNullOrWhiteSpace(_amountText);

    /// <summary>Платёж выполнен: форма заменяется панелью успеха.</summary>
    public bool IsPaid
    {
        get => _isPaid;
        private set
        {
            if (SetProperty(ref _isPaid, value))
            {
                OnPropertyChanged(nameof(IsFormVisible));
                RefreshCanSubmit();
            }
        }
    }

    /// <summary>Показывать ли форму (пока платёж не выполнен).</summary>
    public bool IsFormVisible => !_isPaid;

    /// <summary>Сумма выполненного платежа для панели успеха.</summary>
    public string PaidAmountText => _lastPayment is { } payment
        ? MoneyConverter.Format(payment.Amount, payment.Currency)
        : string.Empty;

    /// <summary>Поставщик выполненного платежа для панели успеха.</summary>
    public string PaidPayeeText => _lastPayment is { } payment
        ? $"{payment.PayeeName} · лицевой счёт {payment.PayerAccount}"
        : string.Empty;

    /// <summary>Остаток счёта после выполненного платежа.</summary>
    public string PaidBalanceText => _lastPayment is { BalanceAfter: { } balance } payment
        ? $"Остаток на счёте: {MoneyConverter.Format(balance, payment.Currency)}"
        : string.Empty;

    /// <summary>Кнопка «Оплатить».</summary>
    public ICommand PayCommand => _payCommand;

    /// <summary>Кнопка «Удалить» в строке шаблона.</summary>
    public ICommand DeleteTemplateCommand => _deleteTemplateCommand;

    /// <summary>Кнопка «Включить/Выключить» в строке автоплатежа.</summary>
    public ICommand ToggleAutoPaymentCommand => _toggleAutoPaymentCommand;

    /// <summary>Кнопка «Удалить» в строке автоплатежа.</summary>
    public ICommand DeleteAutoPaymentCommand => _deleteAutoPaymentCommand;

    /// <summary>Кнопка «Новый платёж» на панели успеха.</summary>
    public ICommand NewPaymentCommand => _newPaymentCommand;

    /// <summary>Кнопка «Квитанция» на панели успеха.</summary>
    public ICommand ReceiptCommand => _receiptCommand;

    /// <summary>Выбранный шаблон (для подсветки строки).</summary>
    public PaymentTemplateRowViewModel? SelectedTemplate
    {
        get => _selectedTemplate;
        set => SetProperty(ref _selectedTemplate, value);
    }

    /// <inheritdoc />
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await LoadAccountsAsync();
            await LoadPayeesAsync();
            await LoadTemplatesAsync();
            await LoadAutoPaymentsAsync();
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

    // Шаблон заполняет форму: поставщик, лицевой счёт и сумма последнего платежа
    private void ApplyTemplate(PaymentTemplateRowViewModel row)
    {
        SelectedTemplate = row;
        var payee = _allPayees.FirstOrDefault(p => p.Id == row.Item.PayeeId);
        if (payee is not null)
        {
            SelectedPayee = payee;
        }
        else
        {
            PayeeSelectionMissing(row.Item.PayeeName);
        }

        PayerAccount = row.Item.PayerAccount;
        AmountText = row.Item.Amount is { } amount
            ? amount.ToString("0.00", CultureInfo.CurrentCulture)
            : string.Empty;
        IsPaid = false;
        ToastService.Instance.Info("Шаблон подставлен", $"{row.Item.PayeeName}: проверьте сумму и нажмите «Оплатить».");
    }

    // Поставщик мог быть деактивирован: шаблон остаётся, но платёж по нему не выполнить
    private void PayeeSelectionMissing(string payeeName)
    {
        ToastService.Instance.Error("Поставщик недоступен",
            $"«{payeeName}» больше не принимается: выберите другого поставщика в справочнике.");
    }

    private async Task LoadAccountsAsync()
    {
        var accounts = await AppState.Api.AccountsMyAsync();
        var keepId = _selectedAccount?.Id;

        Accounts.Clear();
        foreach (var account in accounts.Where(a => a.Currency == "BYN"))
        {
            Accounts.Add(account);
        }

        SelectedAccount = Accounts.FirstOrDefault(a => a.Id == keepId) ?? Accounts.FirstOrDefault();
    }

    private async Task LoadPayeesAsync()
    {
        var payees = await AppState.Api.PaymentsPayeesAsync(new PayeesQuery());
        _allPayees.Clear();
        _allPayees.AddRange(payees);

        var keepId = _selectedPayee?.Id;
        ApplyPayeeFilter();
        SelectedPayee = Payees.FirstOrDefault(p => p.Id == keepId) ?? Payees.FirstOrDefault();
    }

    private void ApplyPayeeFilter()
    {
        var category = _categoryIndex > 0 && _categoryIndex - 1 < Constants.PayeeCategories.Length
            ? Constants.PayeeCategories[_categoryIndex - 1]
            : null;
        var search = _search.Trim();

        Payees.Clear();
        foreach (var payee in _allPayees)
        {
            if (category is not null && payee.Category != category)
            {
                continue;
            }

            if (search.Length > 0
                && !payee.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                && !payee.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Payees.Add(payee);
        }

        if (_selectedPayee is not null && Payees.All(p => p.Id != _selectedPayee.Id))
        {
            SelectedPayee = null;
        }
    }

    private async Task LoadTemplatesAsync()
    {
        var templates = await AppState.Api.PaymentsTemplatesAsync();
        var keepId = _selectedTemplate?.Id;

        Templates.Clear();
        foreach (var template in templates)
        {
            var row = new PaymentTemplateRowViewModel(template, ApplyTemplate);
            Templates.Add(row);
        }

        OnPropertyChanged(nameof(HasTemplates));
        SelectedTemplate = Templates.FirstOrDefault(t => t.Id == keepId);
    }

    private async Task LoadAutoPaymentsAsync()
    {
        var schedules = await AppState.Api.PaymentsSchedulesAsync();

        AutoPayments.Clear();
        foreach (var schedule in schedules)
        {
            AutoPayments.Add(new AutoPaymentRowViewModel(schedule, row => ToggleAutoPaymentAsync(row)));
        }

        OnPropertyChanged(nameof(HasAutoPayments));
    }

    // Валидация формы повторяет серверные правила, затем вызывается payments.execute
    private async Task PayAsync()
    {
        var parsed = MoneyConverter.Instance.ConvertBack(_amountText, typeof(decimal), null, CultureInfo.InvariantCulture);
        if (parsed is not decimal amount)
        {
            AmountError = "Введите сумму";
            return;
        }

        AmountError = Validators.Amount(amount);
        PayerAccountError = Validators.PayerAccount(_payerAccount);
        PurposeError = Validators.Purpose(string.IsNullOrWhiteSpace(_purpose) ? null : _purpose.Trim());
        if (AmountError is not null || PayerAccountError is not null || PurposeError is not null
            || _selectedPayee is null || _selectedAccount is null)
        {
            return;
        }

        if (!await DialogService.Instance.ConfirmAsync(
                "Подтверждение платежа",
                $"{_selectedPayee.Name}: {MoneyConverter.Format(amount, _selectedAccount.Currency)}, "
                + $"лицевой счёт {_payerAccount.Trim()}.\nСписание со счёта {AccountNumberFormatter.Format(_selectedAccount.Number)}.",
                "Оплатить"))
        {
            return;
        }

        var request = new PaymentRequest
        {
            AccountId = _selectedAccount.Id,
            PayeeId = _selectedPayee.Id,
            PayerAccount = _payerAccount.Trim(),
            Amount = amount,
            Purpose = string.IsNullOrWhiteSpace(_purpose) ? null : _purpose.Trim(),
            SaveTemplate = _saveTemplate,
            RepeatDays = RepeatDays,
            // Один ключ на попытку платежа: повтор с тем же ключом не создаст второй платёж (S17)
            RequestId = Guid.NewGuid().ToString("N")
        };
        var summary = $"{_selectedPayee.Name}: {MoneyConverter.Format(amount, _selectedAccount.Currency)}, "
                      + $"лицевой счёт {request.PayerAccount}\n"
                      + $"Списание со счёта {AccountNumberFormatter.Format(_selectedAccount.Number)}.";

        IsBusy = true;
        try
        {
            _lastPayment = await SubmitAsync(request, summary);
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

        // Окно кода закрыто отменой: платёж не выполнен, форма остаётся заполненной
        if (_lastPayment is null)
        {
            return;
        }

        IsPaid = true;
        OnPropertyChanged(nameof(PaidAmountText));
        OnPropertyChanged(nameof(PaidPayeeText));
        OnPropertyChanged(nameof(PaidBalanceText));
        _receiptCommand.RaiseCanExecuteChanged();
        ToastService.Instance.Success("Платёж выполнен", RepeatDays > 0
            ? $"{PaidPayeeText}. Автоплатёж каждые {RepeatDays} дней."
            : PaidPayeeText);

        await ReloadQuietlyAsync();
    }

    // S17: сервер требует одноразовый код и отвечает OTP_REQUIRED, выдавая код в «СМС-центр».
    // С расширения S18 код нужен для любой суммы, а вводится он в отдельном окне, которое не блокирует меню.
    private static async Task<TransactionDto?> SubmitAsync(PaymentRequest request, string summary)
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
            return await AppState.Api.PaymentsExecuteAsync(request);
        }
        catch (ApiException ex) when (ex.Code == ErrorCodes.OtpRequired)
        {
            var dialog = OtpDialogViewModel.ForPayment(request, summary);
            if (await DialogService.Instance.ShowNonModalAsync(dialog))
            {
                return dialog.TransactionResult;
            }

            // Окно закрыто отменой или бизнес-ошибкой, не связанной с кодом (средства, лимит)
            if (dialog.FailureMessage is { } failure)
            {
                ToastService.Instance.Error("Ошибка", failure);
            }

            return null;
        }
    }

    // Квитанция — только чтение: номер операции, дата, поставщик, лицевой счёт, сумма и остаток
    private async Task ShowReceiptAsync()
    {
        if (_lastPayment is { } payment)
        {
            await DialogService.Instance.ShowAsync(new ReceiptDialogViewModel(payment));
        }
    }

    private async Task DeleteTemplateAsync(PaymentTemplateRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (!await DialogService.Instance.ConfirmAsync(
                "Удаление шаблона",
                $"Удалить шаблон «{row.Item.PayeeName}» (лицевой счёт {row.Item.PayerAccount})?",
                "Удалить",
                isDanger: true))
        {
            return;
        }

        try
        {
            await AppState.Api.PaymentsTemplateDeleteAsync(new IdRequest { Id = row.Id });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        ToastService.Instance.Success("Шаблон удалён", row.Item.PayeeName);
        await ReloadQuietlyAsync();
    }

    // Переключение автоплатежа: payments.scheduleSave с текущим периодом и обратным признаком активности
    private async Task ToggleAutoPaymentAsync(AutoPaymentRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await AppState.Api.PaymentsScheduleSaveAsync(new AutoPaymentRequest
            {
                Id = row.Id,
                PeriodDays = row.Item.PeriodDays,
                IsActive = !row.Item.IsActive
            });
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

        ToastService.Instance.Success(row.Item.IsActive ? "Автоплатёж выключен" : "Автоплатёж включён",
            $"{row.PayeeName}: {row.AmountText} {row.PeriodText}");
        await ReloadQuietlyAsync();
    }

    // Удаление автоплатежа: платёж больше не выполняется, история операций остаётся
    private async Task DeleteAutoPaymentAsync(AutoPaymentRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (!await DialogService.Instance.ConfirmAsync(
                "Удаление автоплатежа",
                $"Удалить автоплатёж «{row.PayeeName}» ({row.AmountText} {row.PeriodText}, лицевой счёт {row.PayerAccount})?",
                "Удалить",
                isDanger: true))
        {
            return;
        }

        try
        {
            await AppState.Api.PaymentsScheduleDeleteAsync(new IdRequest { Id = row.Id });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        ToastService.Instance.Success("Автоплатёж удалён", row.PayeeName);
        await ReloadQuietlyAsync();
    }

    private async Task ReloadQuietlyAsync()
    {
        try
        {
            await LoadAccountsAsync();
            await LoadTemplatesAsync();
            await LoadAutoPaymentsAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private void ResetForm()
    {
        IsPaid = false;
        _lastPayment = null;
        OnPropertyChanged(nameof(PaidAmountText));
        OnPropertyChanged(nameof(PaidPayeeText));
        OnPropertyChanged(nameof(PaidBalanceText));
        _receiptCommand.RaiseCanExecuteChanged();
        AmountText = string.Empty;
        Purpose = string.Empty;
        RepeatIndex = 0;
        AmountError = null;
        PayerAccountError = null;
        PurposeError = null;
    }

    private void RefreshCanSubmit()
    {
        OnPropertyChanged(nameof(CanSubmit));
        _payCommand.RaiseCanExecuteChanged();
    }
}
