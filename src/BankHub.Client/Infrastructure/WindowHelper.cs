using System.Windows;

namespace BankHub.Client.Infrastructure;

/// <summary>Общие помощники для окон-надстроек (тосты, диалоги).</summary>
internal static class WindowHelper
{
    /// <summary>
    /// Активное видимое окно приложения (иначе самое новое); тосты и окно подтверждения не считаются.
    /// null — окон нет.
    /// </summary>
    public static Window? FindOwner()
    {
        var app = Application.Current;
        if (app is null)
        {
            return null;
        }

        var windows = app.Windows
            .OfType<Window>()
            .Where(w => w.IsVisible && w is not ToastWindow && w is not OtpWindow)
            .ToList();
        return windows.FirstOrDefault(w => w.IsActive) ?? windows.LastOrDefault();
    }

    /// <summary>Границы окна в DIP; для свёрнутого, развёрнутого окна или null — рабочая область основного экрана.</summary>
    public static Rect BoundsOf(Window? window)
    {
        if (window is null || window.WindowState != WindowState.Normal)
        {
            return SystemParameters.WorkArea;
        }

        return new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
    }
}
