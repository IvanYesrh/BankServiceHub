using System.Collections.ObjectModel;
using System.Windows.Input;
using BankHub.Client.Infrastructure;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Страница «СМС-центр» клиента (расширение S16d): журнал SMS-сообщений, отправленных клиенту
/// при движениях по счёту. Список берётся из notifications.list с каналом Sms, состояние услуги —
/// из services.my: если «SMS-информирование» не подключено, журнал пуст и страница это поясняет.
/// </summary>
public sealed class SmsCenterViewModel : PageViewModel
{
    /// <summary>Заголовок страницы и подпись пункта меню.</summary>
    public const string MenuTitle = "СМС-центр";

    /// <summary>Название услуги в каталоге, включающей SMS-информирование.</summary>
    public const string ServiceName = "SMS-информирование";

    // Журнал не пагинируется: показываются последние сообщения клиента
    private const int RowLimit = 50;

    private readonly AsyncRelayCommand _refreshCommand;
    private bool _isServiceConnected;
    private string _totalText = "Сообщений нет";

    /// <summary>Создаёт страницу журнала; данные загружаются при открытии.</summary>
    public SmsCenterViewModel()
    {
        Items = [];
        _refreshCommand = new AsyncRelayCommand(_ => ReloadAsync(true));
    }

    /// <inheritdoc />
    public override string Title => MenuTitle;

    /// <summary>Сообщения журнала, новые сверху.</summary>
    public ObservableCollection<SmsRowViewModel> Items { get; }

    /// <summary>Есть ли сообщения в журнале.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Услуга «SMS-информирование» подключена у клиента (ClientServiceStatus.Active).</summary>
    public bool IsServiceConnected
    {
        get => _isServiceConnected;
        private set
        {
            if (SetProperty(ref _isServiceConnected, value))
            {
                OnPropertyChanged(nameof(HintText));
                OnPropertyChanged(nameof(EmptyText));
            }
        }
    }

    /// <summary>Счётчик отправленных сообщений: «Отправлено SMS: 3».</summary>
    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    /// <summary>Пояснение о состоянии услуги над журналом.</summary>
    public string HintText => _isServiceConnected
        ? "Услуга «SMS-информирование» подключена: сообщения о движениях по счёту дублируются на телефон. "
          + "Коды подтверждения операций приходят всегда."
        : "Услуга «SMS-информирование» не подключена — SMS о движениях по счёту не приходят. "
          + "Коды подтверждения операций приходят всегда.";

    /// <summary>Текст пустого состояния: он зависит от подключения услуги.</summary>
    public string EmptyText => _isServiceConnected
        ? "Сообщений пока нет: SMS приходят после переводов, пополнений и списаний платы."
        : "SMS не отправлялись: услуга «SMS-информирование» не подключена, кодов подтверждения не запрашивалось.";

    /// <summary>Кнопка «Обновить» — повторная загрузка журнала.</summary>
    public ICommand RefreshCommand => _refreshCommand;

    /// <summary>Загружает журнал и состояние услуги.</summary>
    public override Task LoadAsync()
    {
        return ReloadAsync(false);
    }

    // Журнал и услуги запрашиваются параллельно: страница открывается за один круг обмена
    private async Task ReloadAsync(bool notify)
    {
        IsBusy = true;
        try
        {
            var listTask = AppState.Api.NotificationsListAsync(new NotificationsQuery
            {
                Channel = NotificationChannel.Sms,
                PageSize = RowLimit
            });
            var servicesTask = AppState.Api.ServicesMyAsync();
            await Task.WhenAll(listTask, servicesTask);

            Items.Clear();
            foreach (var item in listTask.Result.Items)
            {
                Items.Add(new SmsRowViewModel(item));
            }

            IsServiceConnected = servicesTask.Result.Any(s =>
                s.ServiceName == ServiceName && s.Status == ClientServiceStatus.Active);

            TotalText = Items.Count == 0
                ? "Сообщений нет"
                : $"Отправлено SMS: {Items.Count}";
            OnPropertyChanged(nameof(HasItems));

            if (notify)
            {
                ToastService.Instance.Success("Журнал обновлён");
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
}
