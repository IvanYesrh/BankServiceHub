using System.Windows.Input;
using BankHub.Shared.Protocol;

namespace BankHub.Client.Infrastructure;

/// <summary>DataContext окна DialogWindow: оборачивает DialogViewModel и даёт кнопкам команды подтверждения и отмены.</summary>
internal sealed class DialogHostViewModel : ViewModelBase
{
    private readonly Action<bool> _close;
    private readonly AsyncRelayCommand _confirmCommand;
    private readonly RelayCommand _cancelCommand;

    public DialogHostViewModel(DialogViewModel dialog, Action<bool> close)
    {
        Dialog = dialog;
        _close = close;
        _confirmCommand = new AsyncRelayCommand(_ => ConfirmAsync());
        _cancelCommand = new RelayCommand(_ => _close(false), _ => !IsBusy);
    }

    /// <summary>Диалог, который показывает окно.</summary>
    public DialogViewModel Dialog { get; }

    /// <summary>Основная кнопка (Enter).</summary>
    public ICommand ConfirmCommand => _confirmCommand;

    /// <summary>Кнопка «Отмена» (Esc); недоступна, пока выполняется подтверждение.</summary>
    public ICommand CancelCommand => _cancelCommand;

    // Ошибка сервера остаётся в окне (красная плашка); ApiException из диалога не должна уходить в тост
    private async Task ConfirmAsync()
    {
        Dialog.ServerError = null;
        IsBusy = true;
        _cancelCommand.RaiseCanExecuteChanged();
        try
        {
            if (await Dialog.ConfirmAsync())
            {
                _close(true);
            }
        }
        catch (ApiException ex)
        {
            Dialog.ServerError = ex.Message;
        }
        finally
        {
            IsBusy = false;
            _cancelCommand.RaiseCanExecuteChanged();
        }
    }
}
