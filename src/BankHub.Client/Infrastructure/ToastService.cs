using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace BankHub.Client.Infrastructure;

/// <summary>
/// Тосты справа внизу активного окна: не более 3, автозакрытие 4 с (ошибки 6 с), закрытие кликом.
/// Каждый тост — отдельное прозрачное окно без активации, поэтому работает в любом окне приложения.
/// </summary>
public sealed class ToastService
{
    private const int MaxToasts = 3;
    private const double ScreenMargin = 16;
    private static readonly TimeSpan NormalLifetime = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan ErrorLifetime = TimeSpan.FromSeconds(6);

    private readonly List<ToastEntry> _toasts = [];

    private ToastService()
    {
    }

    /// <summary>Единственный экземпляр сервиса.</summary>
    public static ToastService Instance { get; } = new();

    /// <summary>Успех (зелёная полоса).</summary>
    public void Success(string title, string? message = null)
    {
        Show(ToastKind.Success, title, message);
    }

    /// <summary>Информация (синяя полоса).</summary>
    public void Info(string title, string? message = null)
    {
        Show(ToastKind.Info, title, message);
    }

    /// <summary>Предупреждение (жёлтая полоса).</summary>
    public void Warning(string title, string? message = null)
    {
        Show(ToastKind.Warning, title, message);
    }

    /// <summary>Ошибка (красная полоса, показывается 6 с).</summary>
    public void Error(string title, string? message = null)
    {
        Show(ToastKind.Error, title, message);
    }

    // Вызов из любого потока: окна создаются только в UI-потоке
    private void Show(ToastKind kind, string title, string? message)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        if (app.Dispatcher.CheckAccess())
        {
            ShowCore(kind, title, message ?? string.Empty);
        }
        else
        {
            app.Dispatcher.BeginInvoke(new Action(() => ShowCore(kind, title, message ?? string.Empty)));
        }
    }

    private void ShowCore(ToastKind kind, string title, string message)
    {
        var owner = WindowHelper.FindOwner();
        if (owner is null)
        {
            Debug.WriteLine($"Toast без окна-владельца пропущен: {title}");
            return;
        }

        while (_toasts.Count >= MaxToasts)
        {
            Close(_toasts[0]);
        }

        var window = new ToastWindow
        {
            Owner = owner,
            DataContext = new ToastItem(kind, title, message)
        };
        var timer = new DispatcherTimer { Interval = kind == ToastKind.Error ? ErrorLifetime : NormalLifetime };
        var entry = new ToastEntry(window, owner, timer);

        timer.Tick += (_, _) => Close(entry);
        window.MouseLeftButtonUp += (_, _) => Close(entry);
        window.SizeChanged += (_, _) => Reposition();
        window.Closed += (_, _) => Release(entry);

        _toasts.Add(entry);
        window.Show();
        timer.Start();
        Reposition();
    }

    private void Close(ToastEntry entry)
    {
        if (!entry.IsClosed)
        {
            entry.Window.Close();
        }

        Release(entry);
    }

    // Идемпотентно: вызывается и при закрытии окна владельцем, и из Close
    private void Release(ToastEntry entry)
    {
        if (entry.IsClosed)
        {
            return;
        }

        entry.IsClosed = true;
        entry.Timer.Stop();
        _toasts.Remove(entry);
        Reposition();
    }

    // Новейший тост внизу, более старые выше; высота известна после первой компоновки (SizeChanged)
    private void Reposition()
    {
        if (_toasts.Count == 0)
        {
            return;
        }

        var area = WindowHelper.BoundsOf(_toasts[^1].Owner);
        var bottom = area.Bottom - ScreenMargin;
        for (var i = _toasts.Count - 1; i >= 0; i--)
        {
            var window = _toasts[i].Window;
            window.Left = area.Right - window.Width - ScreenMargin;
            window.Top = bottom - window.ActualHeight;
            bottom -= window.ActualHeight;
        }
    }

    private sealed class ToastEntry
    {
        public ToastEntry(ToastWindow window, Window owner, DispatcherTimer timer)
        {
            Window = window;
            Owner = owner;
            Timer = timer;
        }

        public ToastWindow Window { get; }

        public Window Owner { get; }

        public DispatcherTimer Timer { get; }

        public bool IsClosed { get; set; }
    }
}
