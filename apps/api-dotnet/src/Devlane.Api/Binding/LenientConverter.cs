using System.Text.Json;
using System.Text.Json.Serialization;

namespace Devlane.Api.Binding;

/// <summary>Trường sai kiểu được coi như không gửi, thay vì làm hỏng cả request.</summary>
public sealed class LenientConverter<T> : JsonConverter<T>
{
    /// <inheritdoc />
    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        try
        {
            return document.RootElement.Deserialize<T>(options);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}
