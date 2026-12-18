using BankHub.Client.Infrastructure;
using BankHub.Client.ViewModels.Dialogs;
using BankHub.Shared;
using BankHub.Shared.Dto;
using BankHub.Shared.Protocol;
using BankHub.Shared.Validation;

namespace BankHub.Client.ViewModels.Pages;

/// <summary>
/// Действия оператора по заявке (п. 8.4 и 10.5 ТЗ): взять в работу, одобрить, отклонить,
/// открыть карточку клиента; обновление строки и счётчика новых заявок в меню.
/// </summary>
public sealed partial class QueueViewModel
{
    // Взятие в работу: заявка закрепляется за оператором, строка остаётся в списке с новым статусом
    private async Task TakeInReviewAsync()
    {
        var item = SelectedItem;
        if (item is null)
        {
            return;
        }

        ApplicationDto updated;
        try
        {
            updated = await AppState.Api.ApplicationsTakeInReviewAsync(new IdRequest { Id = item.Id });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            await RefreshRowAsync(item.Id);
            return;
        }

        ApplyRow(updated);
        ToastService.Instance.Success("Заявка взята в работу", $"Заявка №{updated.Id}");
        await RefreshQueueCounterAsync();
    }

    // Решение по заявке: при отклонении комментарий обязателен (та же проверка, что на сервере)
    private async Task DecideAsync(bool approve)
    {
        var item = SelectedItem;
        if (item is null || !item.CanDecide)
        {
            return;
        }

        var comment = string.IsNullOrWhiteSpace(item.DecisionComment) ? null : item.DecisionComment.Trim();
        var error = approve ? Validators.Comment(comment) : Validators.Reason(comment);
        if (error is not null)
        {
            item.CommentError = error;
            return;
        }

        item.CommentError = null;

        var confirmed = await DialogService.Instance.ConfirmAsync(
            approve ? "Одобрить заявку" : "Отклонить заявку",
            approve
                ? $"Заявка №{item.Id} ({item.ClientName}, {item.ObjectText}) будет одобрена."
                : $"Заявка №{item.Id} ({item.ClientName}) будет отклонена. Причина: {comment}",
            approve ? "Одобрить" : "Отклонить",
            isDanger: !approve);
        if (!confirmed)
        {
            return;
        }

        ApplicationDto updated;
        try
        {
            updated = await AppState.Api.ApplicationsDecideAsync(new DecideApplicationRequest
            {
                Id = item.Id,
                Approve = approve,
                Comment = comment
            });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            await RefreshRowAsync(item.Id);
            return;
        }

        ApplyRow(updated);
        ToastService.Instance.Success(
            approve ? "Заявка одобрена" : "Заявка отклонена",
            $"Заявка №{updated.Id} · {item.ClientName}");
        await RefreshQueueCounterAsync();
    }

    // Возврат заявки из работы в очередь (S17): заявка снова новая и доступна любому оператору
    private async Task ReleaseAsync()
    {
        var item = SelectedItem;
        if (item is null || !item.IsInReviewMine)
        {
            return;
        }

        var confirmed = await DialogService.Instance.ConfirmAsync(
            "Возврат заявки",
            $"Вернуть заявку №{item.Id} ({item.ClientName}) в очередь? Её сможет взять в работу любой оператор.",
            "Вернуть");
        if (!confirmed)
        {
            return;
        }

        ApplicationDto updated;
        try
        {
            updated = await AppState.Api.ApplicationsReleaseAsync(new IdRequest { Id = item.Id });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            await RefreshRowAsync(item.Id);
            return;
        }

        ApplyRow(updated);
        ToastService.Instance.Success("Заявка возвращена в очередь", $"Заявка №{updated.Id}");
        await RefreshQueueCounterAsync();
    }

    // Кнопка «Карточка клиента»: та же карточка, что и на странице «Клиенты» (S10b)
    private async Task OpenClientAsync()
    {
        var item = SelectedItem;
        if (item is null)
        {
            return;
        }

        ClientDetailDto detail;
        try
        {
            detail = await AppState.Api.ClientsGetAsync(new IdRequest { Id = item.ClientId });
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
            return;
        }

        await DialogService.Instance.ShowAsync(new ClientDetailDialogViewModel(detail));
    }

    private async Task RefreshRowAsync(int applicationId)
    {
        try
        {
            var updated = await AppState.Api.ApplicationsGetAsync(new IdRequest { Id = applicationId });
            ApplyRow(updated);
        }
        catch (ApiException ex)
        {
            ToastService.Instance.Error("Ошибка", ex.Message);
        }
    }

    // Заменяет строку свежими данными; если заявка больше не подходит под фильтр, строка убирается
    private void ApplyRow(ApplicationDto updated)
    {
        var existing = Items.FirstOrDefault(i => i.Id == updated.Id);
        var index = existing is null ? 0 : Items.IndexOf(existing);

        if (!Fits(updated))
        {
            if (existing is not null)
            {
                Items.Remove(existing);
            }

            OnPropertyChanged(nameof(HasItems));
            SelectedItem = Items.Count == 0 ? null : Items[Math.Min(index, Items.Count - 1)];
            return;
        }

        var row = new QueueItemViewModel(updated, CurrentOperatorId);
        if (existing is null)
        {
            Items.Insert(0, row);
        }
        else
        {
            Items[index] = row;
        }

        OnPropertyChanged(nameof(HasItems));
        SelectedItem = row;
    }

    // Счётчик новых заявок в меню оператора: после действия он берётся заново с сервера
    private static async Task RefreshQueueCounterAsync()
    {
        try
        {
            var queue = await AppState.Api.ApplicationsQueueAsync(new ApplicationsQuery
            {
                Status = ApplicationStatus.New,
                PageSize = 1
            });
            ShellViewModel.Current.NewApplicationsCount = queue.TotalCount;
        }
        catch (ApiException)
        {
            // Счётчик не критичен: при ошибке остаётся прежним, страница работает
        }
    }

    // Подходит ли заявка под текущие фильтры страницы (нужно для push-строк и замены строки)
    private bool Fits(ApplicationDto application)
    {
        if (SelectedStatus is { } status && application.Status != status)
        {
            return false;
        }

        var search = _search.Trim();
        if (search.Length == 0)
        {
            return true;
        }

        return application.ClientName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
               || (application.ServiceName?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }
}
