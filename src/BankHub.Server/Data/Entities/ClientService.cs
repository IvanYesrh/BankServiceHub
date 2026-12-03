using BankHub.Shared;

namespace BankHub.Server.Data.Entities;

/// <summary>Подключение сервиса клиентом (связь «многие ко многим» с историей).</summary>
public class ClientService
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    public int ServiceId { get; set; }

    public ClientServiceStatus Status { get; set; } = ClientServiceStatus.Active;

    public DateTime ConnectedAt { get; set; }

    public DateTime? DisconnectedAt { get; set; }

    /// <summary>Дата последнего начисления абонентской платы (S16b); null у бесплатных сервисов.</summary>
    public DateTime? LastChargedAt { get; set; }

    /// <summary>Дата следующего начисления абонентской платы (S16b); null у бесплатных сервисов.</summary>
    public DateTime? NextChargeAt { get; set; }

    public Client Client { get; set; } = null!;

    public Service Service { get; set; } = null!;

    public List<ServiceCharge> Charges { get; set; } = [];
}
