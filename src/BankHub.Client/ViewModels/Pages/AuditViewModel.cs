using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «Журнал аудита» администратора (п. 10.6 ТЗ): фильтры периода, логина, действия и
/// результата, таблица записей и пагинация по 50 строк (исключение из общего размера страницы 20).
/// </summary>
public sealed class AuditViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "Журнал аудита";

    private const int PageSize = 50;

    // Список действий — п. 8.7 ТЗ и коды расширений S16a–S16j, S17 и S18; сервер фильтрует по точному коду
    private static readonly (string Code, string Title)[] ActionList =
    [
        (AuditActions.LoginSuccess, "Вход выполнен"),
        (AuditActions.LoginFailed, "Неудачный вход"),
        (AuditActions.LoginLocked, "Учётная запись заблокирована"),
        (AuditActions.Logout, "Выход"),
        (AuditActions.SessionReplaced, "Сессия заменена"),
        (AuditActions.SessionTimeout, "Сессия завершена по неактивности"),
        (AuditActions.Disconnect, "Отключение"),
        (AuditActions.Register, "Регистрация клиента"),
        (AuditActions.PasswordChange, "Смена пароля"),
        (AuditActions.PasswordReset, "Сброс пароля"),
        (AuditActions.ProfileUpdate, "Изменение профиля"),
        (AuditActions.Transfer, "Перевод"),
        (AuditActions.Deposit, "Пополнение счёта"),
        (AuditActions.LimitChange, "Изменение лимита"),
        (AuditActions.ServiceCreate, "Создание сервиса"),
        (AuditActions.ServiceUpdate, "Изменение сервиса"),
        (AuditActions.ServiceDisconnect, "Отключение сервиса"),
        (AuditActions.ServiceFee, "Плата за услугу"),
        (AuditActions.ServiceCharge, "Начисление за сервис"),
        (AuditActions.ApplicationCreate, "Подача заявки"),
        (AuditActions.ApplicationReview, "Заявка взята в работу"),
        (AuditActions.ApplicationApprove, "Заявка одобрена"),
        (AuditActions.ApplicationReject, "Заявка отклонена"),
        (AuditActions.ApplicationRelease, "Возврат заявки в очередь"),
        (AuditActions.ApplicationCancel, "Отзыв заявки клиентом"),
        (AuditActions.ClientBlock, "Блокировка клиента"),
        (AuditActions.ClientUnblock, "Разблокировка клиента"),
        (AuditActions.ClientVerify, "Проверка клиента"),
        (AuditActions.Payment, "Платёж в пользу поставщика"),
        (AuditActions.PaymentTemplateDelete, "Удаление шаблона платежа"),
        (AuditActions.AutoPayment, "Автоплатёж"),
        (AuditActions.AutoPaymentEdit, "Настройка автоплатежа"),
        (AuditActions.CardIssue, "Выпуск карты"),
        (AuditActions.CardBlock, "Блокировка карты"),
        (AuditActions.CardUnblock, "Разблокировка карты"),
        (AuditActions.CardReveal, "Показ реквизитов карты"),
        (AuditActions.CardPay, "Оплата с карты"),
        (AuditActions.CardCvvSms, "Новый CVV карты отправлен в SMS"),
        (AuditActions.UserCreate, "Создание сотрудника"),
        (AuditActions.UserUpdate, "Изменение сотрудника"),
        (AuditActions.UserBlock, "Блокировка сотрудника"),
        (AuditActions.UserUnblock, "Разблокировка сотрудника"),
        (AuditActions.OtpIssue, "Выдача кода подтверждения"),
        (AuditActions.OtpSuccess, "Код подтверждения принят"),
        (AuditActions.OtpFailed, "Неверный код подтверждения"),
        (AuditActions.AccessDenied, "Отказ в доступе")
    ];

    private readonly AsyncRelayCommand _refreshCommand;
    private DateTime? _fromDate;
    private DateTime? _toDate;
    private string _login = string.Empty;
    private int _actionIndex;
    private int _resultIndex;

    /// <summary>Создаёт страницу журнала; данные загружаются при открытии.</summary>
    public AuditViewModel()
    {
        Logs = [];
        ActionFilters = ["Все"];
        foreach (var action in ActionList)
        {
            ActionFilters.Add($"{action.Code} — {action.Title}");
        }

        ResultFilters = ["Все", "Успешно", "Ошибка"];
        _refreshCommand = new AsyncRelayCommand(_ => RefreshAsync());
        Pager = new PagerViewModel(ReloadForPagerAsync, PageSize);
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Записи журнала для текущей страницы пагинатора.</summary>
    public ObservableCollection<AuditRowViewModel> Logs { get; }

    /// <summary>Варианты фильтра по действию: «Все» и 45 кодов с русским пояснением.</summary>
    public ObservableCollection<string> ActionFilters { get; }

    /// <summary>Варианты фильтра по результату: «Все», «Успешно», «Ошибка».</summary>
    public ObservableCollection<string> ResultFilters { get; }

    /// <summary>Пагинатор журнала (размер страницы 50, п. 10.6 ТЗ).</summary>
    public PagerViewModel Pager { get; }

    /// <summary>Начало периода (включительно).</summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set
        {
            if (!SetProperty(ref _fromDate, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Конец периода (включительно).</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set
        {
            if (!SetProperty(ref _toDate, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Логин пользователя: фильтр по части логина.</summary>
    public string Login
    {
        get => _login;
        set
        {
            if (!SetProperty(ref _login, value ?? string.Empty))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Индекс фильтра по действию: 0 — все, далее — элемент <see cref="ActionList"/>.</summary>
    public int ActionIndex
    {
        get => _actionIndex;
        set
        {
            if (!SetProperty(ref _actionIndex, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Индекс фильтра по результату: 0 — все, 1 — успешно, 2 — ошибка.</summary>
    public int ResultIndex
    {
        get => _resultIndex;
        set
        {
            if (!SetProperty(ref _resultIndex, value))
            {
                return;
            }

            Pager.Reset();
            _ = ReloadQuietlyAsync();
        }
    }

    /// <summary>Есть ли записи в текущей странице журнала.</summary>
    public bool HasLogs => Logs.Count > 0;

    /// <summary>Кнопка «Обновить» — перезагрузка журнала с текущими фильтрами.</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Загружает первую страницу журнала.</summary>
    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            Pager.Reset();
            await LoadPageAsync();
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

    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            await LoadPageAsync();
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

    private async Task LoadPageAsync()
    {
        var result = await AppState.Api.AuditListAsync(new AuditQuery
        {
            Page = Pager.Page,
            PageSize = Pager.PageSize,
            From = _fromDate,
            To = _toDate,
            UserLogin = string.IsNullOrWhiteSpace(_login) ? null : _login.Trim(),
            Action = SelectedAction,
            Result = SelectedResult
        });

        Logs.Clear();
        foreach (var item in result.Items)
        {
            Logs.Add(new AuditRowViewModel(item));
        }

        Pager.TotalCount = result.TotalCount;
        OnPropertyChanged(nameof(HasLogs));
    }

    // Загрузка для пагинатора: тост показываем сами, исключение пробрасываем, чтобы вернуть страницу
    private async Task ReloadForPagerAsync()
    {
        try
        {
            await LoadPageAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            throw;
        }
    }

    private async Task ReloadQuietlyAsync()
    {
        try
        {
            await LoadPageAsync();
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    private string? SelectedAction => _actionIndex >= 1 && _actionIndex <= ActionList.Length
        ? ActionList[_actionIndex - 1].Code
        : null;

    private AuditResult? SelectedResult => _resultIndex switch
    {
        1 => AuditResult.Success,
        2 => AuditResult.Failure,
        _ => null
    };
}
