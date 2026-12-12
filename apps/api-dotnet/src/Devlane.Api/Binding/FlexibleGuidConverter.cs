using System.Text.Json;
using System.Text.Json.Serialization;

namespace Devlane.Api.Binding;

/// <summary>Đọc GUID ở mọi định dạng mà <see cref="Guid.TryParse(string?, out Guid)"/> chấp nhận.</summary>
public sealed class FlexibleGuidConverter : JsonConverter<Guid>
{
    /// <inheritdoc />
    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && Guid.TryParse(reader.GetString(), out var id) ? id : throw new JsonException("invalid UUID");

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}
