using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Модальные диалоги. Окно DialogWindow закрывает область окна-владельца затемнением и показывает карточку
/// с содержимым DialogViewModel; кнопки и плашку ошибки сервера рисует само окно.
/// Enter — основная кнопка, Esc — отмена; пока выполняется подтверждение, окно закрыть нельзя.
/// </summary>
public sealed class DialogService
{
    private DialogService()
    {
    }

    /// <summary>Единственный экземпляр сервиса.</summary>
    public static DialogService Instance { get; } = new();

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

    // Цикл сообщений модального окна выполняется внутри ShowDialog, поэтому к await результат уже готов
    private static bool ShowModal(DialogViewModel viewModel)
    {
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
