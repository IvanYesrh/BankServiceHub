namespace BankHub.Server.Net;

/// <summary>Группа обработчиков действий протокола; находится рефлексией (Dispatcher.RegisterAll).</summary>
/// <remarks>Реализация — public sealed class XxxHandlers с конструктором XxxHandlers(ServerServices s).</remarks>
public interface IHandlerGroup
{
    /// <summary>Регистрирует действия группы в диспетчере.</summary>
    void Register(Dispatcher d);
}
