namespace BankHub.Shared.Protocol;

/// <summary>Имена push-событий сервера (type="push").</summary>
public static class EventNames
{
    public const string SessionTerminated = "session.terminated";
    public const string NotificationNew = "notification.new";
    public const string BalanceChanged = "balance.changed";
    public const string ApplicationChanged = "application.changed";
    public const string ApplicationCreated = "application.created";
}
