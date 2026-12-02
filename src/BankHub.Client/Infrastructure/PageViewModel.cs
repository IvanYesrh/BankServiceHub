namespace BankHub.Client.Infrastructure;

/// <summary>Базовый класс страниц: заголовок, загрузка данных при открытии и очистка при уходе.</summary>
public abstract class PageViewModel : ViewModelBase
{
    /// <summary>Заголовок страницы (показывается в шапке окна).</summary>
    public abstract string Title { get; }

    /// <summary>Загружает данные страницы; здесь же выполняется подписка на push-события.</summary>
    public virtual Task LoadAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>Вызывается при уходе со страницы; здесь выполняется отписка от push-событий.</summary>
    public virtual void OnLeave()
    {
    }
}
