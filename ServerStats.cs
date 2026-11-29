namespace BankHub.Server.Net;

/// <summary>Потокобезопасные счётчики работы сервера (Interlocked).</summary>
public sealed class ServerStats
{
    private long _totalConnections;
    private long _currentConnections;
    private long _totalRequests;
    private long _totalErrors;
    private long _bytesReceived;
    private long _bytesSent;

    /// <summary>Время старта сервера (UTC).</summary>
    public DateTime StartedAt { get; } = DateTime.UtcNow;

    /// <summary>Всего соединений с момента старта.</summary>
    public long TotalConnections => Interlocked.Read(ref _totalConnections);

    /// <summary>Текущее число открытых соединений.</summary>
    public long CurrentConnections => Interlocked.Read(ref _currentConnections);

    /// <summary>Всего обработанных запросов.</summary>
    public long TotalRequests => Interlocked.Read(ref _totalRequests);

    /// <summary>Запросов, завершившихся ошибкой.</summary>
    public long TotalErrors => Interlocked.Read(ref _totalErrors);

    /// <summary>Принято байт (вместе с префиксами длины кадров).</summary>
    public long BytesReceived => Interlocked.Read(ref _bytesReceived);

    /// <summary>Отправлено байт (вместе с префиксами длины кадров).</summary>
    public long BytesSent => Interlocked.Read(ref _bytesSent);

    /// <summary>Учитывает открытие соединения.</summary>
    public void ConnectionOpened()
    {
        Interlocked.Increment(ref _totalConnections);
        Interlocked.Increment(ref _currentConnections);
    }

    /// <summary>Учитывает закрытие соединения.</summary>
    public void ConnectionClosed()
    {
        Interlocked.Decrement(ref _currentConnections);
    }

    /// <summary>Учитывает обработанный запрос.</summary>
    /// <param name="error">true, если ответ содержит ошибку.</param>
    public void RequestHandled(bool error)
    {
        Interlocked.Increment(ref _totalRequests);
        if (error)
        {
            Interlocked.Increment(ref _totalErrors);
        }
    }

    /// <summary>Добавляет число принятых байт.</summary>
    public void AddBytesReceived(long n)
    {
        Interlocked.Add(ref _bytesReceived, n);
    }

    /// <summary>Добавляет число отправленных байт.</summary>
    public void AddBytesSent(long n)
    {
        Interlocked.Add(ref _bytesSent, n);
    }
}
