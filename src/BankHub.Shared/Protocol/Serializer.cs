using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BankHub.Shared.Protocol;

/// <summary>Единственная точка работы с JSON: camelCase, перечисления строками, даты ISO 8601 UTC, null не пишется.</summary>
public static class Serializer
{
    /// <summary>Общие настройки System.Text.Json для всего проекта.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Сериализует значение в JSON-строку по его фактическому типу.</summary>
    public static string Serialize(object? value)
    {
        return JsonSerializer.Serialize(value, value?.GetType() ?? typeof(object), Options);
    }

    /// <summary>Десериализует JSON-строку; при некорректном JSON выбрасывает JsonException.</summary>
    public static T? Deserialize<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, Options);
    }

    /// <summary>Преобразует значение в JsonElement (для поля payload кадра).</summary>
    public static JsonElement ToElement(object? value)
    {
        return JsonSerializer.SerializeToElement(value, value?.GetType() ?? typeof(object), Options);
    }

    /// <summary>Преобразует payload в объект; для отсутствующего значения или null возвращает default.</summary>
    public static T? FromElement<T>(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return default;
        }

        return element.Value.Deserialize<T>(Options);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // Кириллица пишется как есть (читаемо в Wireshark), а не \uXXXX
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false
        };
        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
        options.Converters.Add(new UtcDateTimeConverter());
        return options;
    }

    /// <summary>Даты всегда передаются в UTC в формате ISO 8601; время без указания Kind считается UTC.</summary>
    private sealed class UtcDateTimeConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            var styles = DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal;
            if (string.IsNullOrEmpty(text) || !DateTime.TryParse(text, CultureInfo.InvariantCulture, styles, out var value))
            {
                throw new JsonException("Некорректная дата");
            }

            return DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            var utc = value.Kind == DateTimeKind.Local
                ? value.ToUniversalTime()
                : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            writer.WriteStringValue(utc.ToString("O", CultureInfo.InvariantCulture));
        }
    }
}
