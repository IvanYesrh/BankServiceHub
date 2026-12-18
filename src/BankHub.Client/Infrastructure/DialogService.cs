using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Диалоги приложения. Модальные: окно DialogWindow закрывает область окна-владельца затемнением и показывает
/// карточку с содержимым DialogViewModel; кнопки и плашку ошибки сервера рисует само окно.
/// Enter — основная кнопка, Esc — отмена; пока выполняется подтверждение, окно закрыть нельзя.
/// С расширения S18 окно ввода одноразового кода (OtpWindow) показывается отдельно и не блокирует главное
/// окно: меню остаётся доступным, клиент может открыть «СМС-центр» и вернуться к вводу.
/// </summary>
public sealed class DialogService
{
    // Отступ окна подтверждения от края главного окна
    private const double ConfirmationMargin = 24;

    private OtpWindow? _confirmation;
    private bool _forceClose;

    private DialogService()
    {
    }

    /// <summary>Единственный экземпляр сервиса.</summary>
    public static DialogService Instance { get; } = new();

    /// <summary>
    /// Открыто ли окно подтверждения кодом. Пока оно открыто, новые операции не отправляются:
    /// сервер выдаёт один код на операцию, и второй запрос его бы обесценил.
    /// </summary>
    public bool HasPendingConfirmation => _confirmation is not null;

    /// <summary>Показывает диалог модально; true — подтверждён, false — отменён или закрыт.</summary>
    public Task<bool> ShowAsync(DialogViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var app = Application.Current;
        if (app is null)
        {
            return Task.FromResult(false);
        }

        // Окна создаются только в UI-потоке
        if (app.Dispatcher.CheckAccess())
        {
            return Task.FromResult(ShowModal(viewModel));
        }

        return app.Dispatcher.InvokeAsync(() => ShowModal(viewModel)).Task;
    }

    /// <summary>Показывает вопрос с кнопками «Отмена» и подтверждения; isDanger рисует подтверждение красным.</summary>
    public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Подтвердить", bool isDanger = false)
    {
        return ShowAsync(new ConfirmDialogViewModel(title, message, confirmText, isDanger));
    }

    /// <summary>
    /// Показывает окно подтверждения, не блокируя главное окно; true — подтверждено, false — отменено или закрыто.
    /// Одновременно открыто не больше одного окна: второй вызов показывает уже открытое и возвращает false.
    /// </summary>
    public Task<bool> ShowNonModalAsync(DialogViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var app = Application.Current;
        if (app is null)
        {
            return Task.FromResult(false);
        }

        if (!app.Dispatcher.CheckAccess())
        {
            return app.Dispatcher.InvokeAsync(() => ShowNonModal(viewModel)).Task.Unwrap();
        }

        return ShowNonModal(viewModel);
    }

    /// <summary>Показывает открытое окно подтверждения поверх остальных окон приложения.</summary>
    public void ActivatePendingConfirmation()
    {
        _confirmation?.Activate();
    }

    /// <summary>
    /// Закрывает окно подтверждения, если оно открыто: вызывается при выходе из аккаунта, завершении сессии
    /// и потере соединения. Ожидающая операция получает результат «отменено».
    /// </summary>
    public void CloseNonModal()
    {
        if (_confirmation is not { } window)
        {
            return;
        }

        if (window.Dispatcher.CheckAccess())
        {
            ForceClose(window);
        }
        else
        {
            window.Dispatcher.BeginInvoke(new Action(() => ForceClose(window)));
        }
    }

    // Цикл сообщений модального окна выполняется внутри ShowDialog, поэтому к await результат уже готов
    private static bool ShowModal(DialogViewModel viewModel)
    {
        // Пока открыто окно подтверждения, другие диалоги не открываются: сначала нужно завершить или отменить его
        if (Instance._confirmation is { } pending)
        {
            pending.Activate();
            ToastService.Instance.Warning("Подтверждение операции",
                "Сначала завершите или отмените подтверждение в открытом окне.");
            return false;
        }

        var owner = WindowHelper.FindOwner();
        var area = AreaOf(owner);
        var window = new DialogWindow
        {
            Left = area.Left,
            Top = area.Top,
            Width = area.Width,
            Height = area.Height
        };
        if (owner is not null)
        {
            window.Owner = owner;
        }

        var result = false;
        var finishing = false;
        var closed = false;
        var host = new DialogHostViewModel(viewModel, ok =>
        {
            if (finishing)
            {
                return;
            }

            // Закрытие откладывается: так оно не пересекается с закрытием по Esc (IsCancel) и с завершением команды
            finishing = true;
            result = ok;
            window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!closed)
                {
                    window.Close();
                }
            }));
        });
        window.DataContext = host;
        window.Closing += (_, e) => e.Cancel = host.IsBusy;
        window.Closed += (_, _) => closed = true;
        window.Loaded += (_, _) => FocusFirstField(window);
        window.ShowDialog();
        return result;
    }

    // Окно подтверждения живёт рядом с главным: результат приходит, когда окно закрыто
    private Task<bool> ShowNonModal(DialogViewModel viewModel)
    {
        if (_confirmation is { } pending)
        {
            pending.Activate();
            return Task.FromResult(false);
        }

        var owner = WindowHelper.FindOwner();
        var window = new OtpWindow();
        if (owner is not null)
        {
            window.Owner = owner;
        }

        PlaceOverOwner(window, owner);

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = false;
        var host = new DialogHostViewModel(viewModel, ok =>
        {
            result = ok;
            // Закрытие откладывается: команда подтверждения в этот момент ещё выполняется
            window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ReferenceEquals(_confirmation, window))
                {
                    window.Close();
                }
            }));
        });
        window.DataContext = host;
        window.Closing += (_, e) => e.Cancel = host.IsBusy && !_forceClose;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_confirmation, window))
            {
                _confirmation = null;
                _forceClose = false;
            }

            // Продолжение операции выполняется уже после закрытия окна, а не внутри события Closed
            completion.TrySetResult(result);
        };
        _confirmation = window;
        window.Show();
        window.Activate();
        return completion.Task;
    }

    // Принудительное закрытие: окно закрывается даже с выполняющимся запросом (сессия уже завершена)
    private void ForceClose(Window window)
    {
        _forceClose = true;
        window.Close();
    }

    // Окно подтверждения ставится в правый верхний угол главного: меню и начало страницы остаются видимыми
    private static void PlaceOverOwner(Window window, Window? owner)
    {
        var area = AreaOf(owner);
        window.Left = Math.Max(area.Left, area.Right - window.Width - ConfirmationMargin);
        window.Top = area.Top + ConfirmationMargin;
    }

    // Развёрнутое окно может быть на любом мониторе, поэтому берутся экранные координаты его содержимого
    private static Rect AreaOf(Window? owner)
    {
        if (owner is { WindowState: WindowState.Maximized, Content: FrameworkElement content }
            && PresentationSource.FromVisual(content) is { CompositionTarget: { } target })
        {
            var topLeft = target.TransformFromDevice.Transform(content.PointToScreen(new Point(0, 0)));
            return new Rect(topLeft, new Size(content.ActualWidth, content.ActualHeight));
        }

        return WindowHelper.BoundsOf(owner);
    }

    // Фокус — на первое поле; если полей нет (подтверждение), фокус остаётся на окне, чтобы Enter сработал на основной кнопке
    private static void FocusFirstField(Window window)
    {
        window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        if (Keyboard.FocusedElement is Button)
        {
            window.Focus();
        }
    }
}
