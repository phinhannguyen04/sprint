using System.Text.Json;
using System.Text.Json.Serialization;

namespace Devlane.Api.Common;

/// <summary>Thời gian trong CSDL là UTC nhưng ODP.NET trả về dạng Unspecified, nên khi ghi JSON phải kèm chữ Z.</summary>
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    /// <inheritdoc />
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDateTime();

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime());
}
