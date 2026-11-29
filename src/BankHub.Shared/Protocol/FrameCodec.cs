using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace BankHub.Shared.Protocol;

/// <summary>Кодек кадров: 4 байта длины тела (big-endian), затем JSON UTF-8.</summary>
public static class FrameCodec
{
    private const int HeaderSize = 4;

    /// <summary>Записывает кадр одним вызовом WriteAsync; возвращает число записанных байт (с префиксом длины).</summary>
    /// <exception cref="InvalidOperationException">Кадр больше Constants.MaxFrameBytes.</exception>
    public static async Task<int> WriteFrameAsync(Stream stream, Frame frame, CancellationToken ct = default)
    {
        var json = Serializer.Serialize(frame);
        var bodyLength = Encoding.UTF8.GetByteCount(json);
        if (bodyLength > Constants.MaxFrameBytes)
        {
            throw new InvalidOperationException("Размер кадра превышает допустимый");
        }

        var total = HeaderSize + bodyLength;
        var buffer = ArrayPool<byte>.Shared.Rent(total);
        try
        {
            BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(0, HeaderSize), (uint)bodyLength);
            Encoding.UTF8.GetBytes(json.AsSpan(), buffer.AsSpan(HeaderSize, bodyLength));
            await stream.WriteAsync(buffer.AsMemory(0, total), ct);
            return total;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Читает один кадр. Возвращает null при корректном закрытии потока между кадрами.
    /// onBytesRead вызывается один раз после чтения целого кадра с числом байт (с префиксом длины).
    /// </summary>
    /// <exception cref="InvalidDataException">Недопустимая длина кадра или некорректный JSON.</exception>
    /// <exception cref="EndOfStreamException">Поток закрыт посреди кадра.</exception>
    public static async Task<Frame?> ReadFrameAsync(Stream stream, Action<int>? onBytesRead = null, CancellationToken ct = default)
    {
        var header = new byte[HeaderSize];
        if (!await ReadExactAsync(stream, header, HeaderSize, ct))
        {
            return null;
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (length == 0 || length > Constants.MaxFrameBytes)
        {
            throw new InvalidDataException("Недопустимый размер кадра");
        }

        var bodyLength = (int)length;
        var buffer = ArrayPool<byte>.Shared.Rent(bodyLength);
        try
        {
            if (!await ReadExactAsync(stream, buffer, bodyLength, ct))
            {
                throw new EndOfStreamException("Соединение закрыто посреди кадра");
            }

            onBytesRead?.Invoke(HeaderSize + bodyLength);
            var json = Encoding.UTF8.GetString(buffer, 0, bodyLength);
            try
            {
                var frame = Serializer.Deserialize<Frame>(json);
                return frame ?? throw new InvalidDataException("Пустой кадр");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("Некорректный JSON кадра", ex);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // false — поток закрыт до получения первого байта; обрыв посреди данных — EndOfStreamException
    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken ct)
    {
        var read = 0;
        while (read < count)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(read, count - read), ct);
            if (n == 0)
            {
                if (read == 0)
                {
                    return false;
                }

                throw new EndOfStreamException("Соединение закрыто посреди кадра");
            }

            read += n;
        }

        return true;
    }
}
