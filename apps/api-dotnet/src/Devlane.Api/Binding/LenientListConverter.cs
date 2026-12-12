using System.Text.Json;
using System.Text.Json.Serialization;

namespace Devlane.Api.Binding;

/// <summary>Danh sách object: giá trị không phải mảng thành null, phần tử không phải object thành phần tử null.</summary>
public sealed class LenientListConverter<T> : JsonConverter<List<T?>> where T : class
{
    /// <inheritdoc />
    public override List<T?>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.ValueKind == JsonValueKind.Array
            ? [.. document.RootElement.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Object ? e.Deserialize<T>(options) : null)]
            : null;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, List<T?> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.AsEnumerable(), options);
}
