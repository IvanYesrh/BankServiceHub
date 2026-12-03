namespace BankHub.Shared.Dto;

/// <summary>Сервис каталога. IsConnected и HasPendingApplication заполняются только для клиента.</summary>
public class ServiceDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal MonthlyFee { get; set; }
    public string? Requirements { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsConnected { get; set; }
    public bool HasPendingApplication { get; set; }
}

/// <summary>Запрос создания или изменения сервиса (Id = 0 — создание).</summary>
public class ServiceEditRequest
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal MonthlyFee { get; set; }
    public string? Requirements { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Запрос списка сервисов каталога.</summary>
public class ServicesQuery
{
    public string? Search { get; set; }
    public string? Category { get; set; }
    public bool OnlyActive { get; set; }
}

/// <summary>Подключение сервиса у клиента.</summary>
public class ClientServiceDto
{
    public int Id { get; set; }
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal MonthlyFee { get; set; }
    public ClientServiceStatus Status { get; set; }
    public DateTime ConnectedAt { get; set; }
    public DateTime? DisconnectedAt { get; set; }

    /// <summary>Дата последнего начисления, если сервис платный (S16b).</summary>
    public DateTime? LastChargedAt { get; set; }

    /// <summary>Дата следующего начисления, если сервис платный (S16b).</summary>
    public DateTime? NextChargeAt { get; set; }
}
